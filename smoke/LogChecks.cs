// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using OpenSimJack.Plugin;
class LogChecks {
 static void Check(bool ok,string step){if(!ok)throw new Exception(step);}
 static void Main(){
    var root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"OpenSimJack-check-"+Guid.NewGuid().ToString("N"))).FullName;
    string folder=Path.Combine(root,"Logs");
    Directory.CreateDirectory(folder);
    Func<int,string> path=days=>Path.Combine(folder,"OpenSimJack-"+DateTime.Today.AddDays(-days).ToString("yyyy-MM-dd")+".log");
    string today=path(0),zip=Path.Combine(root,"Support.zip");
    File.WriteAllText(path(7),"expired");
    File.WriteAllText(path(6),"retained");
    File.WriteAllText(Path.Combine(folder,"Profile.json"),"private");
    File.WriteAllText(Path.Combine(folder,"backup.bin"),"private");
    File.WriteAllText(Path.Combine(folder,"other.log"),"private");
    using(var log=new EventLog(root)){
        Check(log.Level==Severity.WARNING,"default");
        log.Add(Severity.INFO,"ignored");
        log.Add(Severity.WARNING,"USB lost");log.Add(Severity.WARNING,"USB lost");
        log.Add(Severity.ERROR,"CRC mismatch");
    }
    var text=File.ReadAllText(today);
    Check(!File.Exists(path(7)) && File.Exists(path(6)),"retention");
    Check(!text.Contains("ignored") && text.Contains("CRC mismatch") && text.Split(new[]{"USB lost"},StringSplitOptions.None).Length==2 && text.Contains("suppressed"),"filter");
    using(var log=new EventLog(root)){
        log.SetLevel(Severity.ERROR);log.Add(Severity.WARNING,"ignored");
        log.SetLevel(Severity.INFO);log.Add(Severity.INFO,"started");
        log.SetLevel(Severity.DEBUG);log.Add(Severity.DEBUG,"debug");
        log.Export(zip,"English report");
        using(var z=new ZipArchive(File.OpenRead(zip),ZipArchiveMode.Read)){
            Check(z.Entries.Count==3 && z.GetEntry("Diagnostics.txt")!=null,"allowlist");
            foreach(var entry in z.Entries)using(var rd=new StreamReader(entry.Open()))Check(!rd.ReadToEnd().Contains("private"),"privacy");
        }
        text=File.ReadAllText(today);
        Check(!text.Contains("ignored") && text.Contains("started") && text.Contains("debug"),"threshold");
        log.SetLevel(Severity.OFF);
        log.Add(Severity.ERROR,"ignored");
    }
    using(var log=new EventLog(root)){
        Check(log.Level==Severity.OFF && text==File.ReadAllText(today),"off/persistence");
        log.SetLevel(Severity.DEBUG);
        using(var locked=File.Open(today,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){
            log.Add(Severity.WARNING,"blocked");
            Check(SpinWait.SpinUntil(()=>log.Unavailable,3000),"blocked file");
            for(int i=0;i<750;i++)log.Add(Severity.DEBUG,"test "+i);
            log.Add(Severity.ERROR,"important");
            Check(log.Dropped>0,"bounded queue");
            // Replay an older ERROR while new DEBUG entries already fill the queue.
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var entry=typeof(EventLog).GetNestedType("Entry",System.Reflection.BindingFlags.NonPublic);
            var item=Activator.CreateInstance(entry,true);
            entry.GetField("Text").SetValue(item,"restored error");
            entry.GetField("Level").SetValue(item,Severity.ERROR);
            entry.GetField("When").SetValue(item,DateTime.Now);
            typeof(EventLog).GetMethod("Enqueue",flags).Invoke(log,new object[]{item,true});
            log.Add(Severity.INFO,"retained info");
            log.Add(Severity.WARNING,"retained warning");
            bool failed=false;
            try{log.Clear();}catch(IOException){failed=true;}
            Check(failed && File.Exists(path(6)),"safe clear");
        }
        Check(SpinWait.SpinUntil(()=>!log.Unavailable,20000),"recovery");
        var recovered=File.ReadAllText(today);
        foreach(var marker in new[]{"important","restored error","retained info","retained warning"})
            Check(recovered.Contains(marker),"priority "+marker);
        log.Clear();
        Check(Directory.GetFiles(folder).Length==3,"clear scope");
        File.WriteAllText(path(1),new string('a',1024*1024));
        using(var writer=new StreamWriter(today))for(int i=0;i<11000;i++)writer.WriteLine(new string('x',1024));
        log.Add(Severity.ERROR,"after rotation");
        log.Export(zip,"report");
        Check(!File.Exists(path(1)) && new FileInfo(today).Length<=10*1024*1024 && File.ReadAllText(today).Contains("after rotation"),"quota");
    }
    Console.WriteLine("Log checks passed: thresholds, expiry, OFF, privacy, ZIP, lock, priority, retry, cleanup, rotation");
    foreach(var file in Directory.GetFiles(folder))File.Delete(file);
    Directory.Delete(folder);
    foreach(var file in Directory.GetFiles(root))File.Delete(file);
    Directory.Delete(root);
 }
}
