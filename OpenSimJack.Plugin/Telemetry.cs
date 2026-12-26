// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace OpenSimJack.Plugin {
 // All state transitions are serialized. No network call holds the state lock.
 internal sealed class Telemetry {
#if DEBUG
    const string Endpoint="http://127.0.0.1:8787/v1/telemetry";
    internal const string FileName="telemetry.test";
#else
    const string Endpoint="https://opensimjack-api.opensimjack-dashboard.workers.dev/v1/telemetry";
    internal const string FileName="telemetry.v1";
#endif
    readonly string path;
    readonly CancellationToken lifetime;
    readonly Func<DateTime> utc;
    readonly HttpMessageHandler handler;
    readonly object gate=new object();
    readonly Queue<int> pending=new Queue<int>();
    CancellationTokenSource session;
    string id="";
    // 0 = consent only, 1 = compatible, 2 = verified write.
    int stage, rejected=-1;
    long attempt, success, retry;
    bool running;
    internal bool? Consent {get;private set;}
    internal bool StorageError {get;private set;}
    internal DateTime Last {get{lock(gate)return new DateTime(success,DateTimeKind.Utc);}}
    internal event Action Changed;
    internal Task Worker {get;private set;}=Task.CompletedTask;
    internal Telemetry(string file,CancellationToken end,HttpMessageHandler transport=null,Func<DateTime> now=null){
        path=file;lifetime=end;handler=transport;utc=now??(()=>DateTime.UtcNow);
        if(path==null)return;
        try{
            if(!File.Exists(path))return;
            if(new FileInfo(path).Length>512)throw new InvalidDataException();
            var f=File.ReadAllLines(path);
            if(f.Length!=7 || (f[0]!="yes" && f[0]!="no"))throw new InvalidDataException();
            Guid parsed;
            if(f[1]!="" && (!Guid.TryParseExact(f[1],"D",out parsed) || f[1][14]!='4' ||
                "89ab".IndexOf(f[1][19])<0))throw new InvalidDataException();
            int saved=int.Parse(f[2]), invalid=int.Parse(f[6]);
            long tried=Ticks(f[3]), ok=Ticks(f[4]), wait=Ticks(f[5]);
            if(saved<0 || saved>2 || invalid< -1 || invalid>saved ||
                (f[1]=="" && (f[0]=="yes" || saved!=0 || tried!=0 || ok!=0 || wait!=0)))
                throw new InvalidDataException();
            id=f[1];stage=saved;attempt=tried;success=ok;retry=wait;rejected=invalid;
            Consent=f[0]=="yes";
            if(Consent==true)session=CancellationTokenSource.CreateLinkedTokenSource(end);
        }catch(Exception){Consent=null;StorageError=true;}
    }
    static long Ticks(string value)=>new DateTime(long.Parse(value),DateTimeKind.Utc).Ticks;
    bool Save(){
        if(path==null)return true;
        var temp=path+".tmp";
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllLines(temp,new[]{Consent==true?"yes":"no",id,stage.ToString(),
                attempt.ToString(),success.ToString(),retry.ToString(),rejected.ToString()});
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
            StorageError=false;
            return true;
        }catch(Exception){
            StorageError=true;
            try{File.Delete(temp);}catch(Exception){}
            return false;
        }
    }
    internal void Choose(bool enabled){
        CancellationTokenSource old;
        lock(gate){
            if(lifetime.IsCancellationRequested || (Consent==enabled && !StorageError))return;
            old=session;session=null;pending.Clear();
            Consent=enabled;
            if(enabled && id=="")id=Guid.NewGuid().ToString("D");
            if(!Save()){
                Consent=false;
                // Never leave a previous opt-in on disk if revocation cannot be saved.
                try{File.Delete(path);}catch(Exception){}
            }else if(enabled){
                session=CancellationTokenSource.CreateLinkedTokenSource(lifetime);
                QueueIfDue(true);
            }
        }
        if(old!=null){old.Cancel();old.Dispose();}
    }
    internal void Open(){lock(gate)QueueIfDue(false);}
    internal void Observe(bool verifiedWrite){
        lock(gate){
            int next=verifiedWrite?2:1;
            if(session==null || lifetime.IsCancellationRequested || stage>=next)return;
            stage=next;
            if(Save())QueueIfDue(true);
        }
    }
    void QueueIfDue(bool immediate){
        if(session==null || lifetime.IsCancellationRequested || rejected==stage || pending.Contains(stage))return;
        long now=utc().Ticks;
        if(now<retry || (!immediate && attempt>0 && now>=attempt && now-attempt<TimeSpan.TicksPerDay))return;
        if(path==null && handler==null)return;
        pending.Enqueue(stage);
        if(running)return;
        running=true;
        Worker=Task.Run((Func<Task>)Drain);
    }
    async Task Drain(){
        while(true){
            CancellationToken token;
            int sent;
            lock(gate){
                if(pending.Count==0 || session==null || lifetime.IsCancellationRequested){
                    running=false;return;
                }
                sent=pending.Dequeue();
                token=session.Token;
                attempt=utc().Ticks;
                if(!Save()){pending.Clear();running=false;return;}
            }
            bool accepted=false,invalid=false;
            long defer=0;
            try{
                string json=new JavaScriptSerializer().Serialize(new {
                    schema_version=1,installation_id=id,has_compatible_controller=sent>=1,has_successful_write=sent==2
                });
                using(var client=handler==null?
                    new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}):new HttpClient(handler,false))
                using(var body=new StringContent(json,Encoding.UTF8,"application/json")){
                    client.Timeout=TimeSpan.FromSeconds(5);
                    client.MaxResponseContentBufferSize=4096;
                    token.ThrowIfCancellationRequested();
                    using(var response=await client.PostAsync(Endpoint,body,token).ConfigureAwait(false)){
                        int code=(int)response.StatusCode;
                        if(code==200){
                            var text=await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                            var obj=new JavaScriptSerializer{RecursionLimit=4}.Deserialize<Dictionary<string,object>>(text);
                            object ok;
                            accepted=obj!=null && obj.TryGetValue("ok",out ok) && ok is bool && (bool)ok;
                        }else if(code==429){
                            defer=utc().AddDays(1).Ticks;
                            var after=response.Headers.RetryAfter;
                            if(after!=null)defer=Math.Max(defer,(after.Date??new DateTimeOffset(utc()).Add(after.Delta??TimeSpan.Zero)).UtcTicks);
                        }else invalid=code==400 || code==404 || code==405 || code==413 || code==415;
                    }
                }
            }catch(Exception){ /* Offline, cancelled or invalid response. No payload logging or retry loop. */ }
            lock(gate){
                if(token.IsCancellationRequested || session==null || session.Token!=token)continue;
                if(accepted)success=utc().Ticks;
                if(invalid)rejected=sent;
                if(defer>0){retry=defer;pending.Clear();}
                if(accepted || invalid || defer>0)Save();
            }
            try{Changed?.Invoke();}catch(Exception){ /* Host shutting down. */ }
        }
    }
 }
}
