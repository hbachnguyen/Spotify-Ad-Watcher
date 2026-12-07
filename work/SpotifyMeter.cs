using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal sealed class SpotifyMeter : IDisposable
{
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator {}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Devices { void EnumAudioEndpoints(int flow,int mask,out DeviceList result); }
    [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface DeviceList { void GetCount(out uint count);void Item(uint i,out Device device); }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device { void Activate(ref Guid iid,uint context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object result); }
    [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Manager { void Reserved0();void Reserved1();void GetSessionEnumerator(out Sessions result); }
    [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Sessions { void GetCount(out int count);void GetSession(int i,[MarshalAs(UnmanagedType.IUnknown)]out object session); }
    [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Session {void State();void Display();void SetDisplay();void Icon();void SetIcon();void Group();void SetGroup();void Register();void Unregister();void Identifier();void Instance();void GetProcessId(out uint pid);}
    [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Meter {void GetPeakValue(out float value);}
    readonly List<Meter> meters=new List<Meter>();
    readonly Stopwatch age=new Stopwatch();
    static void Release(object o){if(o!=null)Marshal.ReleaseComObject(o);}
    public void Dispose(){foreach(var m in meters)Release(m);meters.Clear();}
    void Scan(){
        Dispose();age.Restart();
        var ids=new HashSet<uint>();
        foreach(var p in Process.GetProcessesByName("Spotify"))using(p)ids.Add((uint)p.Id);
        Devices devices=null;DeviceList list=null;
        try{
            devices=(Devices)new DeviceEnumerator();devices.EnumAudioEndpoints(0,1,out list);
            uint endpoints;list.GetCount(out endpoints);
            for(uint e=0;e<endpoints;e++){
                Device device=null;object manager=null;Sessions sessions=null;
                try{
                    list.Item(e,out device);var iid=typeof(Manager).GUID;device.Activate(ref iid,23,IntPtr.Zero,out manager);
                    ((Manager)manager).GetSessionEnumerator(out sessions);int count;sessions.GetCount(out count);
                    for(int i=0;i<count;i++){
                        object session=null;
                        try{
                            sessions.GetSession(i,out session);uint pid;((Session)session).GetProcessId(out pid);
                            if(ids.Contains(pid)){meters.Add((Meter)session);session=null;}
                        }catch(COMException){}finally{Release(session);}
                    }
                }catch(COMException){}finally{Release(sessions);Release(manager);Release(device);}
            }
        }finally{Release(list);Release(devices);}
    }
    internal float Peak(){
        try{
            if(!age.IsRunning||age.ElapsedMilliseconds>4000)Scan();
            float peak=0;
            foreach(var m in meters){float sample;m.GetPeakValue(out sample);peak=Math.Max(peak,sample);}
            return peak;
        }catch(COMException){return 0;}catch(InvalidCastException){return 0;}
    }
}
