// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System.Linq;
using System;
using OpenSimJack.SDK;
using System.IO;
using System.Reflection;
using System.Windows.Controls;
class Smoke {
 [STAThread] static void Main(){
    AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
        string file=Path.Combine(@"C:\Program Files (x86)\SimHub",new AssemblyName(e.Name).Name+".dll");
        return File.Exists(file)?Assembly.LoadFrom(file):null;
    };
    var t=Assembly.LoadFrom("OpenSimJack.Plugin.dll").GetType("OpenSimJack.Plugin.OpenSimJackPlugin",true);
    var asm=t.Assembly;
    var root=(ScrollViewer)System.Windows.Markup.XamlReader.Load(asm.GetManifestResourceStream("Panel.xaml"));
    var dt=asm.GetType("OpenSimJack.Plugin.Dashboard");
    ((Image)root.FindName("Mark")).Source=(System.Windows.Media.ImageSource)t.GetMethod("Logo",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null);
    var logsRoot=Path.Combine(Path.GetTempPath(),"OSJ-smoke-"+Guid.NewGuid().ToString("N"));
    var logType=asm.GetType("OpenSimJack.Plugin.EventLog");
    var logger=Activator.CreateInstance(logType,new object[]{logsRoot});
    var d=Activator.CreateInstance(dt,new object[]{root,System.Threading.CancellationToken.None,logger});
    var flags=BindingFlags.NonPublic|BindingFlags.Instance;
    var usb=new byte[64];usb[0]=3;usb[62]=6;usb[63]=2;
    for(int i=0;i<3;i++){
        usb[47+i]=1;usb[44+i]=3;usb[38+i]=2;
        for(int j=0;j<=10;j++)usb[2+11*i+j]=(byte)(10*j);
        BitConverter.GetBytes((short)800).CopyTo(usb,50+2*i);
        BitConverter.GetBytes((short)-14000).CopyTo(usb,56+2*i);
    }

    dt.GetMethod("LoadReadback",flags).Invoke(d,new object[]{usb,"TEST1",true,false});
    dt.GetMethod("Identify",flags).Invoke(d,new object[]{new ControllerInfo(0x314b,0x012a,0x0200,"Simjack Pedals","TEST1"),"2.5.1",true});
    foreach(var n in new[]{"online","sensors","loaded"})dt.GetField(n,flags).SetValue(d,true);
    ((byte[])dt.GetField("axes",flags).GetValue(d))[0]=1;
    var tick=(Action)Delegate.CreateDelegate(typeof(Action),d,dt.GetMethod("Refresh",flags));
    var proc=System.Diagnostics.Process.GetCurrentProcess();
    AppDomain.MonitoringIsEnabled=true;
    foreach(var level in new[]{"OFF","DEBUG"}){
        logType.GetMethod("SetLevel").Invoke(logger,new object[]{Enum.Parse(asm.GetType("OpenSimJack.Plugin.Severity"),level)});
        for(int i=0;i<3000;i++)tick();
        GC.Collect();
        var cpu=proc.TotalProcessorTime;
        long before=AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
        for(int i=0;i<50000;i++)tick();
        long bytes=AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize-before;
        Console.WriteLine("{0} {1} 50k idle ticks CPU {2}ms allocated {3} bytes",asm.GetName().Version,level,(proc.TotalProcessorTime-cpu).TotalMilliseconds,bytes);
    }
    ((IDisposable)logger).Dispose();
 }
}
