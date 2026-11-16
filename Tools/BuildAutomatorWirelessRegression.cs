using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace OutBuild
{
    // Copied into the tool's assembly in disposable validation projects only.
    public static class BuildAutomatorWirelessRegression
    {
        private static int checks, failed;
        private static void Check(bool value, string name)
        {
            checks++;
            if (!value) { failed++; Debug.LogError("WIRELESS_FAIL " + name); }
        }
        private static Device Live(string id, string serial = "FIRE1234", string transport = "Wi-Fi")
        {
            return new Device { Id = id, HardwareId = serial, Transport = transport, Name = "KFTUWI", State = "device" };
        }
        private static AdbResult Ok(string output = "") { return new AdbResult { ExitCode = 0, Output = output }; }
        private const string Collision = "adb-FIRE1234-guid (2)\t_adb-tls-connect._tcp\t192.168.0.134:41609\n";

        public static async void Run()
        {
            try
            {
                Parser();
                Registry();
                await Retry();
                await Controller();
                await BuildPause();
                Debug.Log("BUILD_AUTOMATOR_WIRELESS_RESULT checks=" + checks + " failed=" + failed);
                EditorApplication.Exit(failed == 0 ? 0 : 1);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(2); }
        }

        private static async Task BuildPause()
        {
            var controller = BuildController.Instance;
            var tick = typeof(BuildController).GetMethod("Tick", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int commands = 0;
            controller.RunAdb = (exe, token, timeout, args) => { commands++; return Task.FromResult(Ok("List of devices attached\n")); };
            bool cancelled = false;
            Task pending = controller.scheduler.Run(async token =>
            {
                try { await Task.Delay(10000, token); }
                catch (OperationCanceledException) { cancelled = true; throw; }
            }, true);
            using (BuildRefreshPause.Begin())
            {
                Check(BuildRefreshPause.IsPaused, "build holds machine-wide discovery pause");
                try { await pending; } catch (OperationCanceledException) { }
                Check(cancelled && !controller.scheduler.Busy, "build cancels and drains existing background discovery");
                using (BuildRefreshPause.Begin()) { Check(BuildRefreshPause.IsPaused, "nested build scope remains paused"); }
                Check(BuildRefreshPause.IsPaused, "nested scope cannot release outer build pause");
                tick.Invoke(controller, null);
                await controller.RefreshDevices(CancellationToken.None, false);
                Check(commands == 0, "paused ticks and explicit refresh issue no ADB commands");
            }
            Check(!BuildRefreshPause.IsPaused, "successful build releases discovery pause");
            try { using (BuildRefreshPause.Begin()) { throw new OperationCanceledException(); } }
            catch (OperationCanceledException) { }
            Check(!BuildRefreshPause.IsPaused, "cancelled or failed build releases discovery pause");
            string folder = Path.Combine(Path.GetDirectoryName(MachineSettingsStore.DefaultPath), "build-leases");
            Directory.CreateDirectory(folder);
            string other = Path.Combine(folder, "other-editor.lock");
            using (File.Open(other, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                Check(BuildRefreshPause.IsPaused, "another Editor's held lease pauses discovery");
                tick.Invoke(controller, null);
                Check(commands == 0, "another Editor's build prevents automatic reconnect");
            }
            Check(!BuildRefreshPause.IsPaused, "released or crashed Editor's stale lease cannot freeze discovery");
            tick.Invoke(controller, null);
            var due = (double)typeof(BuildController).GetField("nextRefresh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(controller);
            Check(due > EditorApplication.timeSinceStartup && commands == 0, "resume waits normal interval instead of reconnect burst");
            controller.machine.autoRefresh = true;
            typeof(BuildController).GetField("nextRefresh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(controller, 0d);
            typeof(BuildController).GetField("nextMachineRefresh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(controller, double.MaxValue);
            tick.Invoke(controller, null);
            Check(commands > 0, "automatic discovery resumes after build pause");
            new BuildRefreshPreprocessor().OnPreprocessBuild(null);
            Check(BuildRefreshPause.IsPaused, "Unity native build callback also pauses discovery");
            typeof(BuildRefreshPause).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);
            Check(!BuildRefreshPause.IsPaused, "native build completion or failure releases on next update");
        }

        private static void Parser()
        {
            var services = Adb.ParseServices("List of discovered mdns services\n" + Collision +
                "adb-FIRE1234-guid\t_adb-tls-connect._tcp\t192.168.0.134:40225\n" +
                "adb-FIRE1234-pair (3)  _adb-tls-pairing._tcp.  [fe80::1234]:45678\r\n" +
                "malformed _adb-tls-connect._tcp 192.168.0.2:0\n");
            Check(services.Count == 3, "parse collision, ordinary and IPv6 pairing services");
            var current = services.FirstOrDefault(s => s.Endpoint == "192.168.0.134:41609");
            Check(current != null && current.Name == "adb-FIRE1234-guid (2)", "preserve complete instance name");
            Check(current != null && current.MatchesTransport("192.168.0.134:41609"), "collision matches endpoint");
            Check(current != null && current.MatchesTransport("adb-FIRE1234-guid (2)._adb-tls-connect._tcp."), "collision matches named transport");
            Check(services.Count(s => s.Pairing) == 1, "pairing remains separate");
            Check(!WirelessReconnect.Targets(services.Where(s => s.Pairing), new string[0]).Any(), "never connect to pairing port");
            Check(MachineSettingsStore.NormalizeMdnsInstance("adb-FIRE1234-guid (2)._adb-tls-connect._tcp.") == "adb-fire1234-guid (2)", "remember collision identity");
            Check(MachineSettingsStore.NormalizeMdnsInstance("bad\nname").Length == 0, "reject control characters");
        }

        private static void Registry()
        {
            var store = new MachineSettingsStore(Path.Combine(BuildStorage.Root, "registry.json"));
            const string old = "192.168.0.134:40000", fresh = "192.168.0.135:41000";
            var state = store.Observe(new[] { Live(old), Live("FIRE1234", "FIRE1234", "USB") });
            string key = state.devices.Single().key;
            store.Rename(key, "My Fire"); store.MarkPaired(key);
            store.RememberMdns(key, "adb-FIRE1234-guid");
            var selection = new LocalState { selectedDevices = new List<string> { old }, requireDeviceSelection = true };
            MachineSettingsStore.ReconcileSelection(selection, store.Read());
            store.AddEndpoint("192.168.0.134:40001"); // unidentified placeholder remains independent
            state = store.Observe(new[] { Live(fresh), Live("FIRE1234", "FIRE1234", "USB") });
            var saved = state.devices.Single(d => d.hardwareId == "FIRE1234");
            Check(!saved.aliases.Contains(old), "retire old IP and port after verified replacement");
            Check(saved.aliases.Contains(fresh) && saved.aliases.Contains("FIRE1234"), "retain current endpoint and USB");
            Check(saved.key == key && saved.nickname == "My Fire" && saved.pairedWireless, "preserve key, nickname and pairing");
            Check(saved.mdnsInstances.Contains("adb-fire1234-guid"), "retain stable discovery identity");
            Check(MachineSettingsStore.ReconcileSelection(selection, state) && selection.selectedDevices.SequenceEqual(new[] { fresh }), "selection follows pruned endpoint by hardware identity");
            Check(selection.requireDeviceSelection && selection.selectionIdentities.Single().transport == fresh, "selection intent and identity retained");
            for (int i = 0; i < 20; i++) state = store.Observe(new[] { Live("192.168.0.135:" + (42000 + i)) });
            saved = state.devices.Single(d => d.hardwareId == "FIRE1234");
            Check(saved.aliases.Count(a => a.Contains(":")) == 1, "twenty rotations do not accumulate addresses");
            string latest = saved.id;
            state = store.Observe(new[] { new Device { Id = old, State = "offline", Transport = "Wi-Fi" }, Live(latest) });
            Check(MachineSettingsStore.Find(state, old) == null, "retired offline ADB listing cannot recreate saved device");
            state = store.Observe(new[] { Live(latest), Live("192.168.0.135:5555") });
            Check(state.devices.Single(d => d.hardwareId == "FIRE1234").aliases.Contains(latest), "preserve simultaneous live TCP transports");
            state = store.Observe(new[] { Live("192.168.0.200:43000", "OTHER1234") });
            Check(state.devices.Single(d => d.hardwareId == "FIRE1234").aliases.Contains(latest), "other hardware cannot prune device");
            state = store.Observe(new[] { Live("192.168.0.135:5555", "OTHER1234") });
            Check(!state.devices.Single(d => d.hardwareId == "FIRE1234").aliases.Contains("192.168.0.135:5555"), "reassigned IP never merges hardware");
            var conflict = new LocalState { selectedDevices = new List<string> { "192.168.0.135:5555" },
                selectionIdentities = new List<DeviceSelection> { new DeviceSelection { transport = "192.168.0.135:5555", hardwareId = "FIRE1234" } } };
            MachineSettingsStore.ReconcileSelection(conflict, state);
            Check(conflict.selectedDevices.Count == 0 && conflict.requireDeviceSelection, "IP reassignment clears unsafe selection");
            state = store.Observe(new[] { Live("192.168.0.135:44000", "") });
            Check(state.devices.Single(d => d.hardwareId == "FIRE1234").aliases.Contains(latest), "unknown hardware cannot prune");
            state = store.Observe(new[] { Live("FIRE1234", "FIRE1234", "USB") });
            Check(state.devices.Single(d => d.hardwareId == "FIRE1234").aliases.Contains(latest), "USB observation retains wireless fallback");
            Check(state.devices.Any(d => d.id == "192.168.0.134:40001"), "unverified manually saved endpoint is preserved");
            state = store.Forget(key);
            MachineSettingsStore.ReconcileSelection(selection, state);
            Check(selection.selectedDevices.Count == 0, "forget still clears device selection");
        }

        private static async Task Retry()
        {
            var retry = new WirelessReconnect();
            var attempts = new List<string>();
            double time = 0;
            await retry.TryConnect(new[] { "old:40000" }, t => { attempts.Add(t); return Task.FromResult(Ok("already connected")); },
                () => Task.FromResult(false), () => time, CancellationToken.None);
            Check(!retry.CanAttempt("old:40000", time), "unusable success response backs off");
            bool ready = await retry.TryConnect(new[] { "old:40000", "new:41000" }, t => { attempts.Add(t); return Task.FromResult(Ok()); },
                () => Task.FromResult(true), () => time, CancellationToken.None);
            Check(ready && attempts.SequenceEqual(new[] { "old:40000", "new:41000" }), "new port bypasses old cooldown");
            Check(retry.CanAttempt("old:40000", time), "verified recovery resets cooldown");
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel(); bool cancelled = false;
                try { await retry.TryConnect(new[] { "unused" }, t => Task.FromResult(Ok()), () => Task.FromResult(true), () => time, cts.Token); }
                catch (OperationCanceledException) { cancelled = true; }
                Check(cancelled, "cancellation still stops discovery");
            }
        }

        private static async Task Controller()
        {
            var controller = BuildController.Instance;
            controller.sharedStore = new MachineSettingsStore(Path.Combine(BuildStorage.Root, "controller.json"));
            controller.machine = controller.sharedStore.Observe(new[] { Live("192.168.0.134:40225") });
            string key = controller.machine.devices.Single().key;
            controller.sharedStore.Rename(key, "Fire tablet"); controller.sharedStore.MarkPaired(key);
            controller.machine = controller.sharedStore.Read();
            controller.local = new LocalState { selectedDevices = new List<string> { "192.168.0.134:40225" }, selectionIdentities = null, requireDeviceSelection = true };
            controller.adb = "fake-adb"; controller.adbChecked = true;
            var commands = new List<string>(); bool connected = false, advertise = true;
            controller.RunAdb = (exe, token, timeout, args) =>
            {
                string command = string.Join(" ", args); commands.Add(command);
                if (command == "mdns services") return Task.FromResult(Ok(advertise ? Collision : "List of discovered mdns services\n"));
                if (args[0] == "connect" && args[1] == "192.168.0.134:41609") connected = true;
                if (args[0] == "connect") return Task.FromResult(new AdbResult { ExitCode = connected ? 0 : 1 });
                if (command == "devices -l") return Task.FromResult(Ok("List of devices attached\nUSBOTHER device model:Other\n" +
                    (connected ? "192.168.0.134:41609 device model:KFTUWI\n" : "")));
                if (args.Length >= 5 && args[2] == "shell") return Task.FromResult(Ok(args[1] == "USBOTHER" ? "OTHER1234" : "FIRE1234"));
                throw new Exception("Unexpected command: " + command);
            };
            await controller.RefreshDevices(CancellationToken.None, false);
            Check(connected && commands.Contains("connect 192.168.0.134:41609"), "background discovery connects collision endpoint without manual refresh");
            var saved = controller.machine.devices.Single(d => d.hardwareId == "FIRE1234");
            Check(!saved.aliases.Contains("192.168.0.134:40225"), "controller prunes previous port");
            Check(controller.local.selectedDevices.SequenceEqual(new[] { "192.168.0.134:41609" }), "controller preserves selection without prior identity metadata");
            Check(controller.Selected.Count == 1 && controller.Selected[0].HardwareId == "FIRE1234", "deployment resolves selected physical device");
            Check(saved.nickname == "Fire tablet" && saved.pairedWireless, "controller retains nickname and pairing");
            Check(saved.mdnsInstances.Contains("adb-fire1234-guid (2)"), "controller remembers collision service identity");
            Check(controller.devices.Any(d => d.Id == "USBOTHER" && d.Ready), "other USB device remains ready");
            int before = commands.Count(c => c.StartsWith("connect "));
            await controller.RefreshDevices(CancellationToken.None, false);
            Check(commands.Count(c => c.StartsWith("connect ")) == before, "healthy device is not reconnected");
            Check(!commands.Any(c => c.Contains("kill-server") || c.Contains("disconnect") || c.Contains("pair ")), "no global resets, disconnects or automatic pairing");
            advertise = false; connected = false;
            before = commands.Count(c => c.StartsWith("connect "));
            await controller.RefreshDevices(CancellationToken.None, false);
            Check(connected && commands.Count(c => c.StartsWith("connect ")) > before, "background recovery probes saved endpoint when mDNS is empty");
            Check(controller.Selected.Count == 1 && controller.Selected[0].HardwareId == "FIRE1234", "saved fallback preserves selected device");
            controller.sharedStore.AddEndpoint("10.1.0.1:5555");
            controller.sharedStore.AddEndpoint("10.1.0.2:5555");
            controller.machine = controller.sharedStore.Read();
            before = commands.Count(c => c.StartsWith("connect "));
            await controller.RefreshDevices(CancellationToken.None, false);
            Check(commands.Count(c => c.StartsWith("connect ")) == before + 1, "empty mDNS probes only one unavailable saved device per round");
            Check(controller.Selected.Count == 1, "unavailable saved devices cannot steal deployment selection");
            controller.devices.ForEach(device => device.State = "offline");
            var recoveryCommands = new List<string>();
            controller.RunAdb = (exe, token, timeout, args) =>
            {
                recoveryCommands.Add(string.Join(" ", args));
                if (args[0] == "mdns") return Task.FromResult(Ok("List of discovered mdns services\n"));
                if (args[0] == "devices") return Task.FromResult(Ok("List of devices attached\n192.168.0.134:41609 offline\n"));
                return Task.FromResult(new AdbResult { TimedOut = true });
            };
            await controller.RecoverWirelessDevices(CancellationToken.None, false);
            Check(!recoveryCommands.Any(command => command.Contains("reconnect") || command.Contains("disconnect") || command.Contains("kill-server")),
                "background probe failures never reset or disconnect device transports");
        }
    }
}
