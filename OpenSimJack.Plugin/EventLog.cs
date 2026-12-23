// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace OpenSimJack.Plugin {
 internal enum Severity { OFF, ERROR, WARNING, INFO, DEBUG }

 // Only fixed English messages and typed technical fields may enter this queue.
 internal sealed class EventLog : IDisposable {
    const int Capacity=512;
    const long Limit=10*1024*1024;
    const string Prefix="OpenSimJack-";
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    static readonly Encoding Utf8=new UTF8Encoding(false);
    readonly string setting;
    public readonly string Folder;
    readonly object sync=new object(),files=new object();
    readonly LinkedList<Entry> queue=new LinkedList<Entry>();
    readonly Dictionary<string,DateTime> recent=new Dictionary<string,DateTime>();
    sealed class Entry { public Severity Level; public string Text; public DateTime When; }
    volatile Severity level;
    volatile bool down,closed;
    bool running,paused,hasTrimmed;
    long dropped,duplicates;
    Task worker=Task.CompletedTask;
    Timer retry;
    public Severity Level=>level;
    public bool Unavailable=>down;
    public long Dropped=>Interlocked.Read(ref dropped);
    public bool Enabled(Severity s)=>!closed && s!=Severity.OFF && level>=s;
    public EventLog(string root){
        Folder=Path.Combine(root,"Logs");setting=Path.Combine(root,"log-level.settings");
        level=Severity.WARNING;
        try{
            Severity saved;
            if(File.Exists(setting) && Enum.TryParse(File.ReadAllText(setting).Trim(),out saved) && Enum.IsDefined(typeof(Severity),saved))level=saved;
        }catch(Exception){down=true;}
        lock(sync)if(level!=Severity.OFF)Schedule();
    }
    public void SetLevel(Severity next){
        if(!Enum.IsDefined(typeof(Severity),next))throw new ArgumentOutOfRangeException();
        lock(files){
            Directory.CreateDirectory(Path.GetDirectoryName(setting));
            File.WriteAllText(setting,next.ToString(),Utf8);
            lock(sync){
                level=next;
                if(next==Severity.OFF){
                    queue.Clear();recent.Clear();duplicates=0;StopRetry();down=false;
                }else{StopRetry();Schedule();}
            }
        }
    }
    public void Add(Severity severity,string message,bool group=true){
        if(!Enabled(severity))return;
        var now=DateTime.Now;
        lock(sync){
            if(!Enabled(severity))return;
            if(group && severity<=Severity.WARNING){
                DateTime last;
                int timing=message.IndexOf(" duration_ms=",StringComparison.Ordinal);
                var signature=timing<0?message:message.Substring(0,timing);
                if(recent.TryGetValue(signature,out last) && now>=last && (now-last).TotalSeconds<30){duplicates++;return;}
                if(recent.Count>=128)recent.Clear();
                recent[signature]=now;
            }
            Enqueue(new Entry{Level=severity,Text=message,When=now},false);
            Schedule();
        }
    }
    // Caller holds sync. Keep the newest entries within the lowest priority.
    void Enqueue(Entry item,bool retrying){
        if(queue.Count>=Capacity){
            Interlocked.Increment(ref dropped);
            var victim=queue.First;
            for(var n=victim.Next;n!=null && victim.Value.Level!=Severity.DEBUG;n=n.Next)
                if(n.Value.Level>victim.Value.Level)victim=n;
            if(item.Level>victim.Value.Level || retrying && item.Level==victim.Value.Level)return;
            queue.Remove(victim);
        }
        if(retrying)queue.AddFirst(item);else queue.AddLast(item);
    }
    void Schedule(){
        if(running || paused || closed || level==Severity.OFF)return;
        running=true;
        worker=Task.Run(Drain);
    }
    void StopRetry(){
        paused=false;
        if(retry!=null){retry.Dispose();retry=null;}
    }
    void Drain(){
        bool failed=false;
        try{
            lock(files){
                if(level==Severity.OFF)return;
                Directory.CreateDirectory(Folder);
                if(!hasTrimmed){Trim(0,TodayPath());hasTrimmed=true;}
                FlushBatch();
                down=false;
            }
        }catch(Exception){failed=true;down=true;}
        finally{
            lock(sync){
                running=false;
                if(!closed && level!=Severity.OFF){
                    if(failed){
                        paused=true;
                        retry=new Timer(_=>{lock(sync){StopRetry();Schedule();}},null,15000,Timeout.Infinite);
                    }else if(queue.Count!=0)Schedule();
                }
            }
        }
    }
    // Call under files. Producers never acquire the file lock.
    string TodayPath()=>Path.Combine(Folder,Prefix+DateTime.Today.ToString("yyyy-MM-dd",Inv)+".log");
    void FlushBatch(){
        Entry[] batch;
        long repeated;
        lock(sync){batch=queue.ToArray();queue.Clear();repeated=duplicates;duplicates=0;}
        if(batch.Length==0 && repeated==0)return;
        var lines=new StringBuilder();
        foreach(var e in batch)
            lines.Append(e.When.ToString("yyyy-MM-dd HH:mm:ss.fff",Inv)).Append(" [").Append(e.Level).Append("] ").AppendLine(e.Text);
        if(repeated>0)lines.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff",Inv)).Append(" [SUMMARY] Repeated events suppressed: ").AppendLine(repeated.ToString(Inv));
        string path=TodayPath();
        try{
            var text=lines.ToString();
            if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            Trim(Utf8.GetByteCount(text),path);
            File.AppendAllText(path,text,Utf8);
        }catch(Exception){
            lock(sync){
                duplicates+=repeated;
                for(int i=batch.Length-1;i>=0;i--){
                    Enqueue(batch[i],true);
                }
            }
            throw;
        }
    }
    IEnumerable<FileInfo> Owned(){
        if(!Directory.Exists(Folder))yield break;
        foreach(var f in new DirectoryInfo(Folder).EnumerateFiles(Prefix+"*.log")){
            DateTime date;
            if(f.Name.Length==Prefix.Length+14 && f.Name.EndsWith(".log",StringComparison.Ordinal) &&
               DateTime.TryParseExact(f.Name.Substring(Prefix.Length,10),"yyyy-MM-dd",Inv,DateTimeStyles.None,out date) &&
               (f.Attributes&FileAttributes.ReparsePoint)==0)yield return f;
        }
    }
    void Trim(int extra,string current){
        var filesByDay=Owned().OrderBy(f=>f.Name,StringComparer.Ordinal).ToList();
        long total=filesByDay.Sum(f=>f.Length)+extra;
        string cutoff=Prefix+DateTime.Today.AddDays(-6).ToString("yyyy-MM-dd",Inv)+".log";
        foreach(var f in filesByDay){
            if(string.CompareOrdinal(f.Name,cutoff)>=0 && total<=Limit)continue;
            long size=f.Length;
            if(f.FullName==current){
                // Keep the newest complete lines if one day alone fills the quota.
                var tmp=Path.Combine(Folder,Path.GetRandomFileName());
                try{
                    using(var input=f.OpenRead())
                    using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)){
                        input.Position=Math.Max(0,size-Limit/2);
                        int b;do{b=input.ReadByte();}while(b>=0 && b!=10);
                        input.CopyTo(output);
                    }
                    File.Replace(tmp,f.FullName,null);
                    total-=size-new FileInfo(f.FullName).Length;
                }finally{if(File.Exists(tmp))File.Delete(tmp);}
            }else{f.Delete();total-=size;}
        }
        if(total>Limit)throw new IOException();
    }
    public void Clear(){
        lock(files){
            var entries=Owned().ToArray();
            if(entries.Any(f=>f.IsReadOnly))throw new UnauthorizedAccessException();
            // Check for locked logs before deleting any of them.
            foreach(var f in entries)using(f.Open(FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
            foreach(var f in entries)f.Delete();
            lock(sync){queue.Clear();recent.Clear();duplicates=0;Interlocked.Exchange(ref dropped,0);}
        }
    }
    public void Export(string target,string report){
        string tmp=Path.Combine(Path.GetDirectoryName(target),Path.GetRandomFileName());
        try{
            lock(files){
                if(level!=Severity.OFF && !paused){
                    Directory.CreateDirectory(Folder);
                    FlushBatch();
                }
                using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))
                using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)){
                    using(var writer=new StreamWriter(zip.CreateEntry("Diagnostics.txt").Open(),Utf8))
                        writer.WriteLine(report);
                    long left=Limit;
                    foreach(var f in Owned().OrderByDescending(x=>x.Name,StringComparer.Ordinal)){
                        if(f.Length>left || string.CompareOrdinal(f.Name,Prefix+DateTime.Today.AddDays(-6).ToString("yyyy-MM-dd",Inv))<0)continue;
                        left-=f.Length;
                        using(var input=f.OpenRead())
                        using(var output=zip.CreateEntry("Logs/"+f.Name).Open())input.CopyTo(output);
                    }
                }
            }
            if(File.Exists(target))File.Replace(tmp,target,null);else File.Move(tmp,target);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    public void Dispose(){
        Task done;
        lock(sync){
            if(closed)return;
            StopRetry();
            if(level!=Severity.OFF && (queue.Count>0 || duplicates>0))Schedule();
            closed=true;done=worker;
        }
        try{
            if(done.Wait(600) && level!=Severity.OFF){
                lock(sync)if(queue.Count==0 && duplicates==0)return;
                Task.Run(()=>{lock(files)FlushBatch();}).Wait(300);
            }
        }catch(Exception){down=true;}
    }
 }
}
