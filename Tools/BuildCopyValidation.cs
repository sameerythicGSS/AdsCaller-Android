using System;
using System.IO;
using System.Linq;
using OutBuild;
using UnityEngine;

public static class BuildCopyValidation
{
    static int checks;
    static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        checks++;
    }
    public static void Run()
    {
        string root = Path.Combine(BuildStorage.Root, "CopyValidation", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        string primary = Path.Combine(root, "primary"), first = Path.Combine(root, "first"), second = Path.Combine(root, "second");
        Directory.CreateDirectory(primary);
        string artifact = Path.Combine(primary, "game.apk");
        File.WriteAllText(artifact, "new build");
        File.WriteAllText(artifact + ".build-manifest.json", "manifest");
        File.WriteAllText(Path.Combine(primary, "helper.txt"), "helper");
        var store = new MachineSettingsStore(Path.Combine(root, "settings.json"));
        store.SetOutputFolder(primary);
        store.AddOutputFolder(first); store.AddOutputFolder(second); store.AddOutputFolder(first);
        Check(store.Read().additionalOutputFolders.Count == 2, "Settings persist and deduplicate");
        store.SetRevealBuild(false);
        Check(store.Read().additionalOutputFolders.Count == 2, "Other settings preserve locations");
        store.ReplaceOutputFolder(first, first + "-edited");
        Check(store.Read().additionalOutputFolders[0] == first + "-edited", "Edit destination");
        store.RemoveOutputFolder(first + "-edited");
        Check(store.Read().additionalOutputFolders.SequenceEqual(new[] { second }), "Remove destination");
        File.WriteAllText(store.FilePath, "{\"schemaVersion\":1,\"outputFolder\":\"\"}");
        Check(store.Read().additionalOutputFolders.Count == 0, "Legacy settings default to no copies");
        Check(BuildStorage.CopyOutputRoots(primary, new[] { first, first + Path.DirectorySeparatorChar, primary, second }).Length == 2, "Normalize duplicate and primary destinations");
        bool rejected = false;
        try { BuildStorage.CopyOutputRoots(primary, new[] { Path.Combine(primary, "nested") }); } catch (ArgumentException) { rejected = true; }
        Check(rejected, "Reject nested destinations");
        rejected = false;
        try { BuildStorage.CopyOutputRoots(primary, new[] { "Assets" }); } catch (ArgumentException) { rejected = true; }
        Check(rejected, "Reject relative destinations");
        foreach (string destination in new[] { first, second })
        {
            Directory.CreateDirectory(destination);
            File.WriteAllText(Path.Combine(destination, "game.apk"), "old build");
            File.WriteAllText(Path.Combine(destination, "unrelated.txt"), "keep");
            BuildStorage.CopyPublishedBuild(artifact, destination);
            Check(File.ReadAllText(Path.Combine(destination, "game.apk")) == "new build", "Copy and replace main artifact");
            Check(!File.Exists(Path.Combine(destination, "game.apk.build-manifest.json")), "Exclude manifest");
            Check(!File.Exists(Path.Combine(destination, "helper.txt")), "Exclude helper");
            Check(File.ReadAllText(Path.Combine(destination, "unrelated.txt")) == "keep", "Preserve unrelated files");
        }
        using (var locked = File.Open(Path.Combine(first, "game.apk"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            rejected = false;
            try { BuildStorage.CopyPublishedBuild(artifact, first); } catch (IOException) { rejected = true; }
            Check(rejected, "Locked artifact reports copy failure");
        }
        Check(File.ReadAllText(Path.Combine(first, "game.apk")) == "new build", "Failed copy preserves existing artifact");
        Check(File.ReadAllText(artifact) == "new build", "Primary unchanged");
        string folder = Path.Combine(primary, "WebGame"); Directory.CreateDirectory(Path.Combine(folder, "Build"));
        File.WriteAllText(Path.Combine(folder, "Build", "game.wasm"), "payload");
        BuildStorage.CopyPublishedBuild(folder, first);
        Check(File.ReadAllText(Path.Combine(first, "WebGame", "Build", "game.wasm")) == "payload", "Folder artifact copies recursively");
        BuildStorage.CopyPublishedBuild(folder, first);
        Check(!Directory.GetFileSystemEntries(first).Any(p => Path.GetFileName(p).StartsWith(".buildautomator")), "No automator helpers left at copy destination");
        using (var outputLock = BuildStorage.LockOutputDirectory(first))
        {
            rejected = false;
            try { BuildStorage.CopyPublishedBuild(artifact, first); } catch (IOException) { rejected = true; }
            Check(rejected, "Output lock prevents concurrent writes");
        }
        Debug.Log("BUILD_COPY_VALIDATION_PASS checks=" + checks);
    }
}
