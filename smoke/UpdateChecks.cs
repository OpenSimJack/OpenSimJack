// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Web.Script.Serialization;
using OpenSimJack.Plugin;

class UpdateChecks {
    static void Assert(bool pass,string reason){if(!pass)throw new Exception(reason);}
    static object Item(string tag,bool pre=true,bool draft=false,string suffix=".zip"){
        return new {tag_name=tag,prerelease=pre,draft,assets=new[]{new {name="OpenSimJack-"+tag.TrimStart('v')+suffix,state="uploaded",size=42}}};
    }
    static void Main(){
        var beta=ReleaseVersion.Parse("0.23.0-beta.2");
        var rc=ReleaseVersion.Parse("0.23.0-rc.1");
        var stable=ReleaseVersion.Parse("0.23.0");
        var codec=new JavaScriptSerializer();
        var json=codec.Serialize(new[]{Item("v0.23.0-beta.10"),Item("0.23.0-beta.3"),
            Item("0.24.0-alpha"),Item("0.24.0",false,true),Item("1.0.0",false,false,".txt"),
            Item("0.22.3",false),Item("1.1.1",true),Item("2.0.0-rc.2",false)});
        var offer=UpdateFeed.Select(json,beta);
        Assert(offer.Download=="https://github.com/OpenSimJack/OpenSimJack/releases/download/v0.23.0-beta.10/OpenSimJack-0.23.0-beta.10.zip","download");
        Assert(offer.Notes.EndsWith("/tag/v0.23.0-beta.10"),"notes");
        Assert(UpdateFeed.Select(json,stable)==null && UpdateFeed.Select(json,rc)==null,"no beta");
        var next=codec.Serialize(new[]{Item("v0.23.0-rc.2"),Item("v0.23.0",false,false,".exe")});
        Assert(UpdateFeed.Select(next,beta).Download.EndsWith(".exe") && UpdateFeed.Select(next,rc).Version.Number=="0.23.0","stable upgrade");
        Assert(UpdateFeed.Select(next,stable)==null && UpdateFeed.Select("[]",stable)==null,"no update");
        Assert(UpdateFeed.Select(codec.Serialize(new[]{Item("v0.23.0-rc.2")}),rc)!=null,"rc");
        Assert(UpdateOffer.Create(beta,"1.0.0","https://example.org/file.exe")==null &&
            ReleaseVersion.Parse("v1.2.3/../") == null,"untrusted URL");
        var now=DateTime.UtcNow;
        string file=Path.GetTempFileName();
        try{
            new UpdateCache{Attempt=now,Success=now,Offer=offer}.Save(file,beta);
            var cache=UpdateCache.Load(file,beta);
            Assert(cache.Offer.Download==offer.Download && !cache.Due(now.AddHours(23)) && cache.Due(now.AddHours(24)),"cache");
            Assert(UpdateCache.Load(file,stable).Offer==null,"cache version");
            File.WriteAllText(file,"broken");Assert(UpdateCache.Load(file,beta).Due(now),"corrupt cache");
        }finally{File.Delete(file);}
        Console.WriteLine("Update feed: channel policy, direct links, drafts, invalid tags, stale/corrupt cache OK");
    }
}