// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using OpenSimJack.SDK;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace OpenSimJack.Plugin {
 internal sealed class Locale {
    public static readonly string[] BuiltIn={"en-US","pt-BR","es-ES","de-DE","fr-FR","it-IT"};
    readonly Dictionary<string,Dictionary<string,string>> packs=new Dictionary<string,Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,string> originals=new Dictionary<string,string>(StringComparer.Ordinal);
    public IEnumerable<string> Codes=>packs.Keys.OrderBy(x=>x,StringComparer.Ordinal);
    public string Code {get;private set;}="pt-BR";
    public CultureInfo Culture {get;private set;}=CultureInfo.GetCultureInfo("pt-BR");
    public string Percent=>Culture.TwoLetterISOLanguageName=="fr"?"\u00a0%":"%";
    public string Source {get;private set;}="";
    public string this[string key]{
        get{string value;return packs[Code].TryGetValue(key,out value)?value:packs["en-US"][key];}
    }
    public string Format(string key,object value)=>string.Format(Culture,this[key],value);
    public string Key(string source){string key;return source!=null && originals.TryGetValue(source,out key)?key:null;}
    public string Text(string source){var key=Key(source);return key==null?source:this[key];}
    public string Reverse(string value){
        if(string.IsNullOrEmpty(value))return null;
        return packs["en-US"].Keys.FirstOrDefault(k=>this[k]==value);
    }
    public string UsbMessage(UsbError code){
        switch(code){
            case UsbError.BUSY:return this["device.operation_in_progress"];
            case UsbError.DEVICE_MISMATCH:return this["device.different_device"];
            case UsbError.USB_DISCONNECTED:return this["device.usb_unavailable"];
            case UsbError.USB_TIMEOUT:return this["status.read_timed_out"];
            case UsbError.SETTINGS_CHANGED:return this["device.settings_changed_read_again"];
            case UsbError.BACKUP_FAILED:return this["device.backup_not_verified"];
            case UsbError.SOFTWARE_CONFLICT:return this["device.close_the_simulator_and_simjack_control"];
            case UsbError.READBACK_MISMATCH:return this["device.readback_mismatch"];
            case UsbError.FIRMWARE_UNSUPPORTED:return this["device.firmware_unconfirmed_click_refresh_to_retry"];
            case UsbError.CANCELLED:return this["device.restart_cancelled"];
            case UsbError.CRC_MISMATCH:return "CRC — "+this["device.invalid_report"];
            case UsbError.INVALID_REPORT:return this["device.invalid_report"];
            default:return this["label.operation_failed_check_the_connection_and_settings"];
        }
    }
    public string WriteError(UsbError code,bool attempted){
        return this[attempted?"device.unconfirmed_do_not_repeat_read_pedals_again":"device.no_changes_sent"].Trim()+" "+UsbMessage(code);
    }
    public string Firmware(string version){
        Version parsed;
        if(!Version.TryParse(version,out parsed) || parsed.Build<0 || parsed.Revision>=0 || parsed.ToString()!=version)
            return this["device.firmware_unconfirmed_click_refresh_to_retry"];
        return "Firmware "+version+(parsed.CompareTo(new Version(ControllerInfo.MinimumFirmware))<0
            ?this["device.incompatible_minimum_required_version"]+ControllerInfo.MinimumFirmware+"."
            :this["device.has_not_been_validated_changes_are_blocked"]);
    }
    public string Error(string message){
        if(string.IsNullOrEmpty(message))return message;
        var key=Key(message);
        if(key!=null)return this[key];
        if(Code=="pt-BR" || packs[Code].ContainsValue(message) || packs["en-US"].ContainsValue(message))return message;
        return this["label.operation_failed_check_the_connection_and_settings"];
    }
    static readonly Regex Token=new Regex(@"\G""(?:[^""\\\x00-\x1f]|\\(?:[""\\/bfnrt]|u[0-9a-fA-F]{4}))*""",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
    static string Signature(string value){
        var tags=Regex.Matches(value,@"\{\d+(?::[a-zA-Z0-9]+)?\}").Cast<Match>().Select(x=>x.Value).OrderBy(x=>x).ToArray();
        var rest=Regex.Replace(value,@"\{\d+(?::[a-zA-Z0-9]+)?\}","");
        if(rest.Contains("{") || rest.Contains("}"))throw new InvalidDataException("Invalid format");
        return string.Join(",",tags);
    }
    internal static Dictionary<string,string> Parse(string json,Dictionary<string,string> reference,bool full){
        if(json.Length>524288)throw new InvalidDataException();
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        var decoder=new JavaScriptSerializer();
        int p=0;
        Action skip=()=>{while(p<json.Length && " \t\r\n".IndexOf(json[p])>=0)p++;};
        Func<char,bool> take=c=>{skip();if(p>=json.Length || json[p]!=c)return false;p++;return true;};
        Func<string> read=()=>{
            skip();var m=Token.Match(json,p);
            if(!m.Success || m.Length>4096)throw new InvalidDataException();
            p+=m.Length;return decoder.Deserialize<string>(m.Value);
        };
        if(!take('{'))throw new InvalidDataException();
        do{
            var key=read();
            if(!take(':'))throw new InvalidDataException(key);
            var value=read();
            if(string.IsNullOrWhiteSpace(value) || result.ContainsKey(key) ||
               reference!=null && (!reference.ContainsKey(key) || Signature(reference[key])!=Signature(value)))
                throw new InvalidDataException(key);
            Signature(value);
            result.Add(key,value);
        }while(take(','));
        if(!take('}'))throw new InvalidDataException();
        skip();
        if(p!=json.Length || full && reference!=null && result.Count!=reference.Count)throw new InvalidDataException();
        return result;
    }
    public Locale():this(Path.Combine(Path.GetDirectoryName(typeof(Locale).Assembly.Location),"OpenSimJack","Languages")){}
    internal Locale(string folder){
        var asm=typeof(Locale).Assembly;
        foreach(var code in BuiltIn){
            using(var reader=new StreamReader(asm.GetManifestResourceStream("Languages."+code+".json"),Encoding.UTF8))
                packs.Add(code,Parse(reader.ReadToEnd(),packs.Count==0?null:packs["en-US"],true));
        }
        foreach(var pair in packs["pt-BR"])originals[pair.Value]=pair.Key;
        try{
            if(Directory.Exists(folder))foreach(var file in Directory.EnumerateFiles(folder,"*.json").Take(100)){
                try{
                    var code=CultureInfo.GetCultureInfo(Path.GetFileNameWithoutExtension(file)).Name;
                    if(code=="" || packs.ContainsKey(code) || new FileInfo(file).Length>524288)continue;
                    packs.Add(code,Parse(File.ReadAllText(file,new UTF8Encoding(false,true)),packs["en-US"],false));
                }catch(Exception){/* Invalid optional language; keep the built-in dictionaries. */}
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    string Match(string name){
        if(string.IsNullOrEmpty(name))return null;
        string exact=Codes.FirstOrDefault(c=>string.Equals(c,name,StringComparison.OrdinalIgnoreCase));
        if(exact!=null)return exact;
        try{
            var iso=CultureInfo.GetCultureInfo(name).TwoLetterISOLanguageName;
            return BuiltIn.Concat(Codes).FirstOrDefault(c=>CultureInfo.GetCultureInfo(c).TwoLetterISOLanguageName==iso);
        }catch(CultureNotFoundException){return null;}
    }
    public void Select(string choice,string host,string windows){
        string code=Match(choice);Source="";
        if(code==null){code=Match(host);Source="SimHub";}
        if(code==null){code=Match(windows);Source="Windows";}
        if(code==null){code="en-US";Source="default";}
        Code=code;Culture=CultureInfo.GetCultureInfo(code);
    }
 }
}
