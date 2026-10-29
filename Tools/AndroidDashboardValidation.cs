using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
namespace OutBuild {
public sealed class AndroidDashboardValidationWindow : BuildDashboardWindow {
    public static bool simple;
    public static int paints;
    protected override bool SimpleControls { get { return simple; } }
    private new void OnGUI() { base.OnGUI(); if (Event.current.type == EventType.Repaint) paints++; }
}
public static class AndroidDashboardValidation {
    static AndroidDashboardValidationWindow window;
    static int ticks, scenario;
    static bool failed;
    static void Set(string field, object value) { typeof(BuildDashboardWindow).GetField(field, BindingFlags.Instance|BindingFlags.NonPublic).SetValue(window,value); }
    public static void Run() {
        Application.logMessageReceived += (m,s,t) => { if(t==LogType.Error || t==LogType.Exception || t==LogType.Assert) failed=true; };
        var c=BuildController.Instance;
        c.machine.autoRefresh=false;
        c.devices=Adb.ParseDevices("usb-ready device model:Pixel_8\n10.0.0.2:5555 device model:Fire_TV\nusb-offline offline\nusb-unauthorized unauthorized\n");
        c.machine.devices.Clear(); c.local.selectedDevices.Clear(); c.local.selectionIdentities.Clear();
        foreach(var d in c.devices) c.machine.devices.Add(new SavedDevice { key=d.Id, model=d.Name, nickname=d.Name, aliases=new System.Collections.Generic.List<string>{d.Id} });
        c.machine.devices.Add(new SavedDevice { key="saved", model="Saved device", aliases=new System.Collections.Generic.List<string>{"missing"} });
        c.machine.devices[0].aliases.Add("offline-alias");
        c.devices.Add(new Device { Id="offline-alias", State="offline", Transport="Wi-Fi" });
        c.connectionChoices[c.machine.devices[0].key]="offline-alias";
        c.machine.devices[1].pairedWireless=true;
        c.services.Add(new WirelessService { Name="Visible only", Endpoint="10.0.0.9:1234", ServiceType="_adb-tls-connect._tcp", Pairing=false });
        if(c.Selected.Count!=0 || c.devices.Count(d=>d.Ready)!=2) throw new Exception("Validation device fixture invalid");
        window=ScriptableObject.CreateInstance<AndroidDashboardValidationWindow>(); window.Show();
        EditorApplication.update+=Tick;
    }
    static void Tick() {
        try {
            if(++ticks%8!=0) { window.Repaint(); return; }
            AndroidDashboardValidationWindow.simple=scenario<2;
            window.position=new Rect(80,80, scenario%2==0 ? 520:900, 700);
            Set("tab", scenario<2?0:(scenario-2)%3);
            Set("setup", true); Set("advanced", true);
            Set("setupType", scenario%3);
            window.SendEvent(new Event { type=EventType.Layout });
            window.SendEvent(new Event { type=EventType.Repaint });
            Debug.Log("ANDROID_DASHBOARD_SCENARIO "+scenario+" paints="+AndroidDashboardValidationWindow.paints);
            if(++scenario<8) return;
            if(AndroidDashboardValidationWindow.paints==0) throw new Exception("No GUI repaints occurred");
            Debug.Log(failed?"ANDROID_DASHBOARD_FAIL":"ANDROID_DASHBOARD_PASS scenarios=8");
            EditorApplication.update-=Tick; window.Close(); EditorApplication.Exit(failed?1:0);
        } catch(Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }
}}
