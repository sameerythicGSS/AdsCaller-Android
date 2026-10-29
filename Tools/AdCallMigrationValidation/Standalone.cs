using System;
using System.IO;
using System.Text.Json;
namespace UnityEditor
{
    public static class EditorApplication
    {
        public static string applicationContentsPath => Environment.GetEnvironmentVariable("UNITY_EDITOR_DATA") ?? "C:/Program Files/Unity/Hub/Editor/6000.0.79f1/Editor/Data";
    }
}
namespace UnityEngine
{
    public static class Application { public static string dataPath => Path.GetFullPath("Validation/AdCallMigration/Standalone/Assets"); }
    public static class Debug { public static void Log(object message) => Console.WriteLine(message); }
    public static class JsonUtility
    {
        private static JsonSerializerOptions Options(bool indent) => new JsonSerializerOptions { IncludeFields = true, WriteIndented = indent };
        public static string ToJson<T>(T value, bool prettyPrint = false) => JsonSerializer.Serialize(value, Options(prettyPrint));
        public static T FromJson<T>(string value) => JsonSerializer.Deserialize<T>(value, Options(false));
    }
}
internal static class Program
{
    private static void Main() { Directory.CreateDirectory(UnityEngine.Application.dataPath); AdsCallMigrationRegression.Run(); }
}
