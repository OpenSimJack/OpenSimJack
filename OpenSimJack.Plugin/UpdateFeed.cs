// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace OpenSimJack.Plugin {
 internal sealed class ReleaseVersion : IComparable<ReleaseVersion> {
    static readonly Regex Pattern=new Regex(@"\Av?(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})\.(0|[1-9][0-9]{0,8})(?:-(alpha|beta|rc)(?:\.(0|[1-9][0-9]{0,8}))?)?\z",RegexOptions.CultureInvariant);
    internal enum Stage { Alpha,Beta,RC,Stable }
    internal readonly Stage Channel;
    internal readonly string Tag;
    internal string Number=>Tag.TrimStart('v');
    readonly Version core;
    readonly int sequence;
    ReleaseVersion(Match m){
        Tag=m.Value;
        core=new Version(m.Groups[1].Value+"."+m.Groups[2].Value+"."+m.Groups[3].Value);
        Channel=m.Groups[4].Success?(Stage)Enum.Parse(typeof(Stage),m.Groups[4].Value,true):Stage.Stable;
        sequence=m.Groups[5].Success?int.Parse(m.Groups[5].Value,CultureInfo.InvariantCulture):-1;
    }
    internal static ReleaseVersion Parse(string s){
        var match=Pattern.Match(s??"");
        return match.Success?new ReleaseVersion(match):null;
    }
    public int CompareTo(ReleaseVersion other){
        int c=core.CompareTo(other.core);
        if(c==0)c=Channel.CompareTo(other.Channel);
        return c!=0?c:sequence.CompareTo(other.sequence);
    }
    internal bool Accepts(ReleaseVersion candidate)=>candidate!=null && candidate.Channel!=Stage.Alpha &&
        candidate.Channel>=Channel && candidate.CompareTo(this)>0;
 }

 internal sealed class UpdateOffer {
    const string Releases="https://github.com/OpenSimJack/OpenSimJack/releases/";
    internal readonly ReleaseVersion Version;
    internal readonly string Asset;
    internal string Notes=>Releases+"tag/"+Version.Tag;
    internal string Download=>Releases+"download/"+Version.Tag+"/"+Asset;
    UpdateOffer(ReleaseVersion version,string asset){Version=version;Asset=asset;}
    // Never open arbitrary URLs supplied by the API, local cache or test configuration.
    internal static UpdateOffer Create(ReleaseVersion installed,string tag,string asset){
        var v=ReleaseVersion.Parse(tag);
        if(!installed.Accepts(v))return null;
        var name="OpenSimJack-"+v.Number;
        return asset==name+".zip" || asset==name+".exe"?new UpdateOffer(v,asset):null;
    }
 }

 internal static class UpdateFeed {
    internal sealed class Asset {
        public string name {get;set;}
        public string state {get;set;}
        public long size {get;set;}
    }
    internal sealed class Release {
        public string tag_name {get;set;}
        public bool draft {get;set;}
        public bool? prerelease {get;set;}
        public Asset[] assets {get;set;}
    }
    internal static UpdateOffer Select(string json,ReleaseVersion installed){
        var releases=new JavaScriptSerializer{MaxJsonLength=4194304,RecursionLimit=32}.Deserialize<Release[]>(json);
        if(releases==null)throw new InvalidDataException();
        UpdateOffer best=null;
        foreach(var item in releases){
            if(item==null || item.draft || item.assets==null)continue;
            var v=ReleaseVersion.Parse(item.tag_name);
            if(!installed.Accepts(v) || item.prerelease!=(v.Channel!=ReleaseVersion.Stage.Stable))continue;
            foreach(var asset in item.assets){
                if(asset==null || asset.state!="uploaded" || asset.size<=0)continue;
                var offer=UpdateOffer.Create(installed,item.tag_name,asset.name);
                if(offer!=null && (best==null || v.CompareTo(best.Version)>0 ||
                    v.CompareTo(best.Version)==0 && asset.name.EndsWith(".zip",StringComparison.Ordinal)))best=offer;
            }
        }
        return best;
    }
    internal static async Task<UpdateOffer> Fetch(ReleaseVersion installed,CancellationToken end){
        using(var client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false})){
            client.Timeout=TimeSpan.FromSeconds(5);
            client.MaxResponseContentBufferSize=4194304;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("OpenSimJack");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using(var response=await client.GetAsync("https://api.github.com/repos/OpenSimJack/OpenSimJack/releases?per_page=100",end).ConfigureAwait(false)){
                response.EnsureSuccessStatusCode();
                return Select(await response.Content.ReadAsStringAsync().ConfigureAwait(false),installed);
            }
        }
    }
 }

 internal sealed class UpdateCache {
    internal DateTime Attempt,Success;
    internal UpdateOffer Offer;
    internal bool Due(DateTime now)=>Attempt>now || now-Attempt>=TimeSpan.FromHours(24);
    internal static UpdateCache Load(string file,ReleaseVersion installed){
        try{
            if(new FileInfo(file).Length>1024)return new UpdateCache();
            var lines=File.ReadAllLines(file);
            if(lines.Length==5 && lines[0]==installed.Number){
                var attempt=new DateTime(long.Parse(lines[1],CultureInfo.InvariantCulture),DateTimeKind.Utc);
                var success=new DateTime(long.Parse(lines[2],CultureInfo.InvariantCulture),DateTimeKind.Utc);
                var offer=UpdateOffer.Create(installed,lines[3],lines[4]);
                if(success<=attempt && (offer!=null || lines[3]=="" && lines[4]==""))
                    return new UpdateCache{Attempt=attempt,Success=success,Offer=offer};
            }
        }catch(Exception){ /* Missing or corrupt cache. */ }
        return new UpdateCache();
    }
    internal void Save(string file,ReleaseVersion installed){
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllLines(file,new[]{installed.Number,Attempt.Ticks.ToString(CultureInfo.InvariantCulture),
                Success.Ticks.ToString(CultureInfo.InvariantCulture),Offer?.Version.Tag??"",Offer?.Asset??""});
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
 }
}
