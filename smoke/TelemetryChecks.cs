// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using OpenSimJack.Plugin;

class TelemetryChecks {
    sealed class Mock:HttpMessageHandler {
        internal int Code=200;
        internal string Body="{\"ok\":true}";
        internal List<string> Requests=new List<string>();
        internal ManualResetEventSlim Started=new ManualResetEventSlim();
        internal bool Hold,Cancelled;
        internal int Active,Max;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken stop){
            Max=Math.Max(Max,Interlocked.Increment(ref Active));
            try{
                string json=await req.Content.ReadAsStringAsync();
                Require(req.Method==HttpMethod.Post && req.RequestUri.AbsoluteUri=="https://opensimjack-api.opensimjack-dashboard.workers.dev/v1/telemetry" &&
                    req.Content.Headers.ContentType.ToString()=="application/json; charset=utf-8","request");
                Requests.Add(json);
                Started.Set();
                if(Hold)try{await Task.Delay(-1,stop);}catch(OperationCanceledException){Cancelled=true;throw;}
                if(Code==0)throw new HttpRequestException();
                if(Code==-1)throw new TaskCanceledException();
                var response=new HttpResponseMessage((HttpStatusCode)Code){Content=new StringContent(Body)};
                if(Code==429)response.Headers.RetryAfter=new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromHours(48));
                return response;
            }finally{Interlocked.Decrement(ref Active);}
        }
    }
    static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
    static void Wait(Telemetry t){Require(t.Worker.Wait(8000),"worker timeout");}
    static void Main(){
        var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"osj-"+Guid.NewGuid())).FullName;
        var path=Path.Combine(dir,"state");
        var now=DateTime.UtcNow;
        var m=new Mock();
        Func<Telemetry> create=()=>new Telemetry(path,CancellationToken.None,m,()=>now);
        try{
            var t=create();
            t.Open();t.Observe(true);
            Require(!File.Exists(path) && m.Requests.Count==0 && !t.Consent.HasValue,"default off");
            t.Choose(false);t=create();t.Open();t.Observe(true);
            Require(t.Consent==false && File.ReadAllLines(path)[1]=="" && m.Requests.Count==0,"refusal");
            t.Choose(true);t.Open();t.Observe(false);t.Observe(false);t.Observe(true);t.Observe(true);Wait(t);
            Require(t.Last==now && m.Requests.Count==3 && m.Max==1,"milestones");
            string id=File.ReadAllLines(path)[1];
            Require(Guid.Parse(id).ToString("D")==id && id[14]=='4',"uuid");
            for(int i=0;i<3;i++){
                var j=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(m.Requests[i]);
                Require(j.Count==4 && (int)j["schema_version"]==1 && (string)j["installation_id"]==id &&
                    (bool)j["has_compatible_controller"]==(i>=1) && (bool)j["has_successful_write"]==(i==2),"payload");
            }
            t=create();now=now.AddHours(23);t.Open();t.Observe(true);Wait(t);Require(m.Requests.Count==3,"restart");
            now=now.AddHours(1);t.Open();Wait(t);Require(m.Requests.Count==4 && m.Requests[3]==m.Requests[2],"daily");
            t.Choose(false);now=now.AddDays(2);t=create();t.Open();Wait(t);Require(m.Requests.Count==4,"disabled");
            t.Choose(true);Wait(t);Require(m.Requests[4]==m.Requests[2],"identity");
            foreach(int code in new[]{0,-1,400,429,503,200}){
                File.Delete(path);
                m=new Mock{Code=code,Body="{\"ok\":false}"};
                t=create();t.Choose(true);Wait(t);t.Open();Wait(t);
                Require(t.Last==default && m.Requests.Count==1,"failure handling "+code);
                m.Code=200;m.Body="{\"ok\":true}";
                t=create();now=now.AddDays(1);t.Open();Wait(t);
                Require(m.Requests.Count==(code==400 || code==429?1:2),"retry "+code);
                if(code==429){
                    t.Observe(true);Wait(t);Require(m.Requests.Count==1,"rate limit");
                    now=now.AddDays(1);t=create();t.Open();Wait(t);
                    Require(m.Requests.Count==2 && m.Requests[1].Contains("\"has_successful_write\":true"),"retry-after");
                }
            }
            File.Delete(path);
            m=new Mock{Hold=true};t=create();t.Choose(true);Require(m.Started.Wait(2000),"start");
            t.Observe(false);t.Observe(true);t.Choose(false);Wait(t);
            Require(m.Cancelled && m.Requests.Count==1 && t.Last==default,"cancel and discard pending");
            File.WriteAllText(path,"yes");t=create();t.Open();Require(t.Consent==null && t.StorageError,"corrupt");
            Console.WriteLine("Telemetry: opt-in, refusal, exact JSON, cumulative milestones, persistence, daily window, 400/429/503, offline, timeout, cancellation OK");
        }finally{if(File.Exists(path))File.Delete(path);Directory.Delete(dir);}
    }
}
