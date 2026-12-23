// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using HidSharp;

namespace OpenSimJack.SDK {
 public static class PedalWrite {
    static int busy;
    public static bool Valid(string serial)=>serial!=null && Regex.IsMatch(serial,@"\A[A-Za-z0-9_-]{4,64}\z");
    static byte[] Hash(byte[] bytes){using(var h=SHA256.Create())return h.ComputeHash(bytes);}
    static byte[] Identity(string serial){
        if(!Valid(serial))throw new InvalidOperationException("Serial USB indisponível.");
        return Hash(System.Text.Encoding.ASCII.GetBytes(serial.ToUpperInvariant()));
    }
    public static string DirectoryFor(string serial)=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenSimJack","Backups",BitConverter.ToString(Identity(serial),0,8).Replace("-",""));
    static void Check(byte[] b){
        if(b==null || b.Length!=64 || b[0]!=3 || b[1]!=0)
            throw new InvalidOperationException("Configuração incompatível.");
        for(int i=0;i<3;i++){
            var p=Pedal.Decode(b,i);
            if(p.Max<=p.Min)throw new InvalidOperationException("Limites ADC inválidos.");
        }
    }
    public static byte[] Plan(byte[] current,int index,int min,int max){
        return Plan(current,index,min,max,null);
    }
    public static byte[] Plan(byte[] current,int index,int min,int max,Pedal settings){
        Check(current);
        if(index<0 || index>2)throw new ArgumentOutOfRangeException("index");
        int channel=2-index;
        if(current[47+channel]!=1)throw new InvalidOperationException("Canal sem calibração válida.");
        if(min<short.MinValue || max>short.MaxValue || (long)max-min<Calibration.MinimumSpan)
            throw new InvalidOperationException("Faixa ADC inválida.");
        var b=(byte[])current.Clone();
        BitConverter.GetBytes((short)min).CopyTo(b,56+2*channel);
        BitConverter.GetBytes((short)max).CopyTo(b,50+2*channel);
        if(settings!=null){
            if(settings.Bottom<0 || settings.Bottom>99 || settings.Top<0 || settings.Top>99 ||
               settings.Bottom+settings.Top>=100 || settings.Filter<0 || settings.Filter>5 ||
               settings.Type<0 || settings.Type>4 || settings.Points==null || settings.Points.Length!=11 ||
               settings.Points.Any(x=>x<0 || x>100))
                throw new InvalidOperationException("Verifique as zonas, a suavização e os pontos da curva.");
            for(int j=0;j<11;j++)b[2+channel*11+j]=(byte)settings.Points[j];
            b[35+channel]=(byte)settings.Type;
            b[38+channel]=(byte)settings.Filter;
            b[41+channel]=(byte)settings.Top;
            b[44+channel]=(byte)settings.Bottom;
        }
        if(b.SequenceEqual(current))throw new InvalidOperationException("Estes ajustes já estão gravados.");
        return b;
    }
    public static byte[] Backup(string serial,byte[] original){
        Check(original);
        var data=Identity(serial).Concat(original).ToArray();
        return data.Concat(Hash(data)).ToArray();
    }
    public static byte[] DecodeBackup(string serial,byte[] file){
        if(file==null || file.Length!=128 || !Identity(serial).SequenceEqual(file.Take(32)) ||
           !Hash(file.Take(96).ToArray()).SequenceEqual(file.Skip(96)))
            throw new InvalidDataException("Backup inválido ou de outro dispositivo.");
        var b=file.Skip(32).Take(64).ToArray();Check(b);return b;
    }
    public static byte[] Load(string serial,string path){
        using(var f=File.OpenRead(path)){
            if(f.Length!=128)throw new InvalidDataException("Tamanho de backup inválido.");
            using(var r=new BinaryReader(f))return DecodeBackup(serial,r.ReadBytes(128));
        }
    }
    public static string Save(string serial,byte[] current,string folder){
        Directory.CreateDirectory(folder);
        var path=Path.Combine(folder,DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".osjb");
        var bytes=Backup(serial,current);
        using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            f.Write(bytes,0,bytes.Length); f.Flush(true);
        }
        if(!Load(serial,path).SequenceEqual(current))throw new IOException("Backup não confirmado.");
        return path;
    }
    public static void Commit(byte[] current,int index,int min,int max,Func<byte[],int> read,Action<byte[]> write,Pedal settings=null){
        CommitTarget(Plan(current,index,min,max,settings),read,write);
    }
    static void CommitTarget(byte[] target,Func<byte[],int> read,Action<byte[]> write){
        var first=(byte[])target.Clone();
        first[0]=4;
        var second=new byte[64];second[0]=4;second[1]=1;
        int crc=0;
        for(int i=2;i<64;i++){
            crc^=first[i];
            for(int j=0;j<8;j++)crc=(crc>>1)^((crc&1)!=0?0xa001:0);
        }

        second[2]=(byte)crc; second[3]=(byte)(crc>>8); var pages=new[]{first,second};
        var buf=new byte[64];
        for(int k=0;k<2;k++){
            write(pages[k]);
            var timer=Stopwatch.StartNew();
            bool ok=false;
            while(timer.ElapsedMilliseconds<900){
                int n;
                try{n=read(buf);}catch(TimeoutException){continue;}
                if(n==64 && buf[0]==2)continue;
                if((n!=2 && n!=64)||buf[0]!=4||buf[1]!=k)
                    throw new InvalidOperationException("Resposta inesperada ao bloco "+k);
                ok=true;break;
            }
            if(!ok)throw new TimeoutException("Sem confirmação do bloco "+k);
        }
    }
    static bool Running(string name){
        var ps=Process.GetProcessesByName(name);
        foreach(var p in ps)p.Dispose();
        return ps.Length>0;
    }
    static HidStream Open(string serial,UsbFault fault){
        var ds=ControllerInfo.Find(true);
        if(ds.Length==0)throw new IOException("Aguardando reconexão USB.");
        if(ds.Length!=1 || ds[0].GetMaxInputReportLength()!=64 || ds[0].GetMaxOutputReportLength()!=64)
            throw new InvalidOperationException(fault.Report(UsbError.DEVICE_MISMATCH,"validation","MI_01 ausente, ambígua ou incompatível."));
        var controller=ControllerInfo.Describe(ds[0]);
        if(!controller.CanQuery)throw new InvalidOperationException(fault.Report(UsbError.DEVICE_MISMATCH,"validation","Controladora não validada."));
        if(!Valid(serial)||!string.Equals(serial,controller.Serial,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException(fault.Report(UsbError.DEVICE_MISMATCH,"validation","Dispositivo diferente."));
        var s=ds[0].Open();s.ReadTimeout=150;s.WriteTimeout=600;return s;
    }
    internal static byte[] Fetch(Func<byte[],int> read,Action<byte[]> send,Func<bool> stop,bool beforeWrite,UsbFault fault=null){
        fault=fault??new UsbFault();
        string status;
        byte[] first=null;bool valid=false;
        status=DirectQuery.Exchange(b=>{
            int n=read(b);
            if(n==64 && b[0]==3 && b[1]==0)first=(byte[])b.Clone();
            if(n==64 && b[0]==3 && b[1]==1 && b.Skip(4).Any(x=>x!=0))throw new InvalidOperationException(fault.Report(UsbError.INVALID_REPORT,"validation","Extensão desconhecida."));
            return n;
        },send,stop,()=>valid=true,()=>{throw new Recovery.Silent();},
          beforeWrite ? new Action<string>(version=>{
              if(version==null)fault.Report(UsbError.FIRMWARE_UNSUPPORTED,"firmware",null);
              if(version==null)throw new InvalidOperationException("Firmware não confirmado antes de gravar. As edições foram mantidas.");
          }) : null,fault);
        if(!valid || first==null)throw new InvalidOperationException(status);
        return first;
    }

    static bool Blocked()=>Running("SimJackControl")||Running("iRacingSim64DX11");
    // Recovery uses no HID output reports, including when no previous query succeeded.
    public static string RecoverOnly(string expected,Func<bool> stop,UsbFault fault=null){
        fault=fault??new UsbFault();
        if(Interlocked.Exchange(ref busy,1)!=0)return fault.Report(UsbError.BUSY,"device","Operação em andamento.");
        try{
            if(stop() || Blocked())return fault.Report(UsbError.SOFTWARE_CONFLICT,"device","Feche o simulador e o SimJack Control.");
            var devices=ControllerInfo.Find(true);
            if(devices.Length!=1 || devices[0].GetMaxInputReportLength()!=64 || devices[0].GetMaxOutputReportLength()!=64)
                return fault.Report(UsbError.USB_DISCONNECTED,"device","MI_01 ausente, ambígua ou incompatível. Reconecte o cabo USB.");
            var controller=ControllerInfo.Describe(devices[0]);
            if(!controller.CanQuery)return fault.Report(UsbError.DEVICE_MISMATCH,"device","Controladora não validada. Reinício cancelado.");
            var actual=controller.Serial;
            if(!Valid(actual) || (expected!=null && !string.Equals(expected,actual,StringComparison.OrdinalIgnoreCase)))
                return fault.Report(UsbError.DEVICE_MISMATCH,"device","Identidade USB não confirmada. Reinício cancelado.");
            if(stop() || Blocked())return fault.Report(UsbError.CANCELLED,"device","Reinício cancelado.");
            var error=Recovery.Restart(actual);
            return error==null?null:fault.Report(UsbError.RECOVERY_FAILED,"restart",error);
        }catch(Exception ex){return fault.Report(UsbError.RECOVERY_FAILED,"device","Não foi possível reiniciar o USB. "+ex.Message);}
        finally{Interlocked.Exchange(ref busy,0);}
    }
    public static byte[] PlanProfile(byte[] current,Pedal[] profile)=>PlanBatch(current,profile,false);
    public static byte[] PlanScreen(byte[] current,Pedal[] cards)=>PlanBatch(current,cards,true);
    static byte[] PlanBatch(byte[] current,Pedal[] profile,bool useScreenLimits){
        Check(current);
        if(profile==null || profile.Length!=3)throw new InvalidOperationException("Perfil incompleto.");
        var result=(byte[])current.Clone();
        for(int i=0;i<3;i++){
            var p=profile[i].Copy();
            var device=Pedal.Decode(current,i);
            if(!useScreenLimits){p.Min=device.Min;p.Max=device.Max;}
            if(p.Target.HasValue && i==1 && Math.Abs(p.Target.Value-p.LimitFromAdc())<0.00001)p.Target=null;
            p.Max=p.MaximumForWrite(i);p.Target=null;
            if(!p.SameDeviceSettings(device))result=Plan(result,i,p.Min,p.Max,p);
        }
        if(result.SequenceEqual(current))throw new InvalidOperationException("Os três pedais já têm estes ajustes.");
        return result;
    }
    public static void CommitProfile(byte[] current,Pedal[] profile,Func<byte[],int> read,Action<byte[]> write){
        CommitTarget(PlanProfile(current,profile),read,write);
    }
    public static string Apply(string serial,byte[] previous,int index,Pedal requested,bool backup,Func<bool> stop,Action<byte[]> confirmed,Action restartAttempted=null,Pedal[] profile=null,bool fromScreen=false,bool allowRecovery=true,Action<string> stage=null,Action onSend=null,UsbFault fault=null){
        fault=fault??new UsbFault();
        if(Interlocked.Exchange(ref busy,1)!=0)return fault.Report(UsbError.BUSY,"device","Operação em andamento.");
        bool started=false;
        try{
            if(stop() || Blocked())return fault.Report(UsbError.SOFTWARE_CONFLICT,"device","Feche o simulador e o SimJack Control. Nenhum ajuste enviado.");
            byte[] target;
            if(index==-1)target=PlanBatch(previous,profile,fromScreen);
            else{
                var settings=requested.Copy();
                target=Plan(previous,index,settings.Min,settings.MaximumForWrite(index),settings);
                var existing=Pedal.Decode(previous,index);
                if(existing.Max-existing.Min<500)throw new InvalidOperationException("Limites originais fora da faixa.");
            }
            bool recover=allowRecovery && File.Exists(Recovery.Utility()) && Recovery.Present(serial);
            using(var s=Open(serial,fault)){
                var current=Fetch(b=>s.Read(b,0,b.Length),b=>s.Write(b,0,b.Length),stop,true,fault);
                if(!current.SequenceEqual(previous))throw new InvalidOperationException(fault.Report(UsbError.SETTINGS_CHANGED,"validation","Configuração mudou. Leia novamente."));
                if(stop() || Blocked())return fault.Report(UsbError.SOFTWARE_CONFLICT,"device","Cancelado antes da gravação.");
                if(backup){
                    try{Save(serial,current,DirectoryFor(serial));}
                    catch(Exception){fault.Report(UsbError.BACKUP_FAILED,"backup",null);throw;}
                }
                if(stop() || Blocked())return fault.Report(UsbError.SOFTWARE_CONFLICT,"device","Cancelado antes da gravação.");
                stage?.Invoke("write");
                CommitTarget(target,b=>s.Read(b,0,64),b=>{
                    if(stop())throw new OperationCanceledException();
                    started=true;onSend?.Invoke();s.Write(b,0,64);
                });
            }
            bool ok=false;
            stage?.Invoke("connect");
            string msg=Recovery.Verify(recover,()=>{
                using(var s=Open(serial,fault)){
                    stage?.Invoke("verify");
                    var check=Fetch(b=>s.Read(b,0,b.Length),b=>s.Write(b,0,b.Length),stop,false,fault);
                    if(stop())throw new OperationCanceledException();
                    if(!target.SequenceEqual(check))return fault.Report(UsbError.READBACK_MISMATCH,"device","Releitura divergente.");
                    confirmed(check);ok=true;
                    return "Ajustes gravados e verificados. CRC válido.";
                }
            },()=>{stage?.Invoke("connect");restartAttempted?.Invoke();return stop()||Blocked()?"Reinício bloqueado.":Recovery.Restart(serial);},stop,Thread.Sleep);
            if(!ok && fault.Code==UsbError.NONE)fault.Report(UsbError.WRITE_UNCONFIRMED,"verification",null);
            return ok?msg:"Sem confirmação. Não repita. Releia os pedais. "+msg;
        }catch(Exception ex){
            if(fault.Code==UsbError.NONE)fault.Report(UsbFault.Classify(ex),started?"commit":"prepare",null);
            return (started?"Gravação incerta. Não repita. Releia os pedais. ":"Nenhum ajuste enviado. ")+
                (ex is Recovery.Silent?"Sem telemetria MI_01.":ex.Message);
        }finally{Interlocked.Exchange(ref busy,0);}
    }
 }
}
