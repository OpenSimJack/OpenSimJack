// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using OpenSimJack.SDK;

namespace OpenSimJack.Plugin {
    public sealed class SimJackProfile {
        public string signature,profileName;
        public int version;
        public Trio pedals;
        public sealed class Trio { public Channel throttle,brake,clutch; }
        public sealed class Curve { public int? type;public int[] points; }
        public sealed class CalibrationData { public bool calibrated;public int rawMin,rawMax,outputMin,outputMax; }
        public sealed class Channel {
            public CalibrationData calibration;
            public Curve curve;
            public int? deadzoneBottom,deadzoneTop,filter;
        }
        public static SimJackProfile Read(string path){
            using(var f=File.OpenRead(path)){
                if(f.Length>65536)throw new InvalidDataException();
                var data=(SimJackProfile)new DataContractJsonSerializer(typeof(SimJackProfile)).ReadObject(f);
                if(data==null || data.signature!="SimJack Pedals" || data.version!=1 || data.pedals==null)
                    throw new InvalidDataException("Perfil SimJack v1 não reconhecido.");
                return data;
            }
        }
        public Pedal[] ConvertTo(Pedal[] baseline,out double? kg){
            kg=null;
            var settings=baseline.Select(p=>p.Copy()).ToArray();
            var list=new[]{pedals.throttle,pedals.brake,pedals.clutch};
            for(int i=0;i<3;i++){
                var ch=list[i];
                if(ch==null || ch.curve==null)throw new InvalidDataException("Falta um pedal ou uma curva.");
                var p=settings[i];
                p.Bottom=ch.deadzoneBottom??-1;p.Top=ch.deadzoneTop??-1;p.Type=ch.curve.type??-1;
                p.Points=ch.curve.points;p.Filter=ch.filter??-1;p.Target=null;p.Inverted=false;
                ProfileStore.Validate(p,i);
                var c=ch.calibration;
                if(i==1 && c!=null && c.calibrated && c.rawMax>c.rawMin && c.rawMin>=short.MinValue && c.rawMax<=short.MaxValue){
                    double value=Pedal.Kg(c.rawMax-(c.rawMax-c.rawMin)*p.Top/100,c.rawMin);
                    if(value>=1 && value<=200)kg=value;
                }
            }
            return settings;
        }
        public static void Export(string path,string name,Pedal[] settings,Pedal[] device){
            var entries=new Channel[3];
            for(int i=0;i<3;i++){
                var p=settings[i].Copy();ProfileStore.Validate(p,i);
                p.Min=device[i].Min;p.Max=device[i].Max;
                int max=p.MaximumForWrite(i);
                if(max<=p.Min)throw new InvalidDataException("Leia a configuração USB antes de exportar para o SimJack Control.");
                entries[i]=new Channel{filter=p.Filter,deadzoneTop=p.Top,deadzoneBottom=p.Bottom,
                    curve=new Curve{type=p.Type,points=p.Points},
                    calibration=new CalibrationData{calibrated=true,rawMin=p.Min,rawMax=max,outputMin=-32767,outputMax=32767}};
            }
            var data=new SimJackProfile{signature="SimJack Pedals",version=1,profileName=name,
                pedals=new Trio{throttle=entries[0],brake=entries[1],clutch=entries[2]}};
            using(var f=File.Create(path))new DataContractJsonSerializer(typeof(SimJackProfile)).WriteObject(f,data);
        }
    }

    public sealed class ProfileStore {
        readonly string dir;
        const string Ext=".osj.json";
        public ProfileStore(string directory){dir=directory;}
        public static void Validate(Pedal p,int i){
            if(p==null || p.Bottom<0 || p.Top<0 || p.Bottom>99 || p.Top>99 || p.Top+p.Bottom>=100 ||
                p.Filter<0 || p.Filter>5 || p.Type<0 || p.Type>4 || p.Points==null || p.Points.Length!=11 ||
                p.Points.Any(x=>x<0 || x>100) || (p.Target.HasValue && (i!=1 || !(p.Target>=1 && p.Target<=200))))
                throw new InvalidDataException("Perfil contém ajustes inválidos.");
        }
        string FileFor(string name){
            if(string.IsNullOrWhiteSpace(name)||name.Length>60 || name.Trim()!=name || name.EndsWith(".") ||
               name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
               System.Text.RegularExpressions.Regex.IsMatch(name,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                throw new InvalidDataException("Escolha um nome de arquivo válido de até 60 caracteres.");
            return Path.Combine(dir,name+Ext);
        }
        public string[] List(){
            if(!Directory.Exists(dir))return new string[0];
            return Directory.GetFiles(dir,"*"+Ext).Select(Path.GetFileName)
                .Where(n=>n.EndsWith(Ext,StringComparison.OrdinalIgnoreCase) && n.Length>Ext.Length)
                .Select(n=>n.Substring(0,n.Length-Ext.Length)).OrderBy(n=>n).ToArray();
        }
        public void Save(string name,Pedal[] settings,bool replace){
            string file=FileFor(name);
            Directory.CreateDirectory(dir);
            string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
            try{
                Draft.Save(tmp,settings);
                Draft.Open(tmp,settings);
                if(replace && File.Exists(file))File.Replace(tmp,file,null);
                else File.Move(tmp,file);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        public Pedal[] Load(string name,Pedal[] device)=>Draft.Open(FileFor(name),device);
        // USB has no profile name. Match only fields that can be written to the device.
        public string[] Matches(Pedal[] device,int count=3){
            var matches=new System.Collections.Generic.List<string>();
            foreach(var name in List()){
                try{
                    var saved=Load(name,device);
                    bool ok=true;
                    for(int i=0;i<count;i++){
                        var p=saved[i];
                        // Draft.Open substitutes physical ADC bounds and normalizes an exact kg match.
                        if(p.Target.HasValue){
                            p.Max=p.MaximumForWrite(i);
                            p.Target=null;
                        }
                        if(!p.SameDeviceSettings(device[i])){ok=false;break;}
                    }
                    if(ok)matches.Add(name);
                }catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException ||
                    ex is InvalidDataException || ex is System.Runtime.Serialization.SerializationException ||
                    ex is System.Xml.XmlException || ex is InvalidOperationException || ex is ArgumentException){
                    // Ignore a damaged, unsupported or concurrently removed local file.
                }
            }
            return matches.ToArray();
        }
        public void Delete(string name)=>File.Delete(FileFor(name));
        public void Rename(string name,string next)=>File.Move(FileFor(name),FileFor(next));
    }
}


