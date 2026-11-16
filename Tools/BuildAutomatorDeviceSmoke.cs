using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using OutBuild;
using UnityEngine;

public static class BuildAutomatorDeviceSmoke
{
    [Serializable] private sealed class Report
    {
        public bool passed;
        public string error = "";
        public string[] disconnected, connections, ready, selected, aliases;
    }

    // Run in-memory through Pipeline, outside Assets: no import, build or scene edits.
    public static void Begin()
    {
        var controller = BuildController.Instance;
        var type = controller.GetType();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var runner = type.GetField("RunAdb", flags);
        var original = (Func<string, CancellationToken, int, string[], Task<AdbResult>>)runner.GetValue(controller);
        var devices = (List<Device>)type.GetField("devices", flags).GetValue(controller);
        var targets = devices.Where(d => d.Ready && d.Transport == "Wi-Fi" && d.HardwareId == "GR734P04542203W1").Select(d => d.Id).ToArray();
        if (targets.Length == 0) throw new Exception("The known Fire tablet is not ready; no connection was changed.");
        var commands = new List<string>();
        var report = new Report { disconnected = targets };
        string output = "D:/Sam_Data/Projects_Test/AdsCaller-Android/Validation/BuildAutomatorWireless/device-smoke.json";
        Func<CancellationToken, Task> action = async token =>
        {
            runner.SetValue(controller, new Func<string, CancellationToken, int, string[], Task<AdbResult>>((exe, ct, timeout, args) =>
            {
                if (args.Length > 1 && args[0] == "connect") commands.Add(args[1]);
                return original(exe, ct, timeout, args);
            }));
            try
            {
                string adb = (string)type.GetField("adb", flags).GetValue(controller);
                foreach (string target in targets) await original(adb, token, 3000, new[] { "disconnect", target });
                var refresh = type.GetMethod("RefreshDevices", flags, null, new[] { typeof(CancellationToken), typeof(bool) }, null);
                await (Task)refresh.Invoke(controller, new object[] { token, false });
                devices = (List<Device>)type.GetField("devices", flags).GetValue(controller);
                var machine = (MachineSettings)type.GetField("machine", flags).GetValue(controller);
                var local = (LocalState)type.GetField("local", flags).GetValue(controller);
                report.ready = devices.Where(d => d.Ready && d.HardwareId == "GR734P04542203W1").Select(d => d.Id).ToArray();
                report.selected = local.selectedDevices.ToArray();
                report.aliases = machine.devices.Single(d => d.hardwareId == "GR734P04542203W1").aliases.ToArray();
                report.passed = report.ready.Length > 0 && report.ready.Any(id => report.selected.Contains(MachineSettingsStore.NormalizeTransport(id)));
            }
            catch (Exception e) { report.error = e.ToString(); }
            finally
            {
                runner.SetValue(controller, original);
                report.connections = commands.ToArray();
                File.WriteAllText(output, JsonUtility.ToJson(report, true));
            }
        };
        type.GetMethod("StartOperation", flags).Invoke(controller, new object[] { "Checking Fire tablet reconnection", action, false });
    }
}
