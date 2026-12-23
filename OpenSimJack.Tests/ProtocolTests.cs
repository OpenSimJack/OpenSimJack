// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Collections.Generic;
using System.Linq;
using OpenSimJack.SDK;

class ProtocolTests
{
    static void Check(byte[][] input,int commands,bool valid,bool cancel=false)
    {
        int count=0;
        bool confirmed=false;
        var frames=new Queue<byte[]>(input);
        string status=DirectQuery.Exchange(buffer=>{
            var packet=frames.Dequeue();
            packet.CopyTo(buffer,0);
            return packet.Length;
        },request=>{
            if(request.Length!=64 || request[0]!=3 || request[1]!=count || request.Skip(2).Any(x=>x!=0))
                throw new Exception("Unexpected HID output");
            count++;
        },()=>cancel,()=>confirmed=true);
        if(count!=commands || confirmed!=valid)throw new Exception(status);
    }

    static byte[] Hex(string x){
        return Enumerable.Range(0,x.Length/2).Select(i=>Convert.ToByte(x.Substring(i*2,2),16)).ToArray();
    }
    static void TestFirmware(){
        foreach(byte seq in new byte[]{2,7}){
            string id=seq.ToString("x2");
            var query=Hex("300103"+id+new string('0',116)+(seq==2?"4f76":"5f72"));
            var reply=Hex("300183"+id+"00280002010101010103010101020501bf230000e803000000000000000000000301e00100010001e00505000000000000000000000000000000"+(seq==2?"fdab":"edaf"));
            int sent=0;
            var frames=new Queue<byte[]>();
            var other=(byte[])reply.Clone();other[3]++;
            frames.Enqueue(new byte[64]);frames.Enqueue(other);frames.Enqueue(reply);
            string version=FirmwareQuery.Read(b=>{frames.Dequeue().CopyTo(b,0);return 64;},
                q=>{if(!q.SequenceEqual(query))throw new Exception("Firmware request mismatch");sent++;},()=>false,seq);
            if(version!="2.5.1" || sent!=1)throw new Exception("Firmware replay failed "+seq);
            reply[19]^=1;
            if(FirmwareQuery.Read(b=>{reply.CopyTo(b,0);return 64;},q=>{},()=>false,seq)!=null)throw new Exception("Corrupt firmware");
        }
        if(FirmwareQuery.Read(b=>{System.Threading.Thread.Sleep(50);throw new TimeoutException();},q=>{},()=>false)!=null ||
           FirmwareQuery.Read(b=>0,q=>{throw new Exception("sent on cancel");},()=>true)!=null ||
           FirmwareQuery.Read(b=>7,q=>{},()=>false)!=null)throw new Exception("Firmware fallback");
        Console.WriteLine("Firmware 2.5.1: both USB captures, request bytes, CRC, timeout, cancellation and short read OK");
    }
    static void CheckFirmwareGate(byte[] live,byte[] first,byte[] second){
        foreach(string version in new[]{"2.0.6","2.5.0","2.5.1","2.5.2","2.10.0","3.0.0",null}){
            var reply=new byte[64];
            Array.Copy(new byte[]{0x30,1,0x83,2,0,40,0,2},reply,8);
            if(version!=null){
                var v=new Version(version);
                reply[17]=(byte)v.Major;reply[18]=(byte)v.Minor;reply[19]=(byte)v.Build;
                int crc=0;
                foreach(byte x in reply.Take(62))
                    for(int j=0;j<8;j++)crc=(crc>>1)^(((crc^(x>>j))&1)==1?0xA001:0);
                reply[62]=(byte)crc;reply[63]=(byte)(crc>>8);
            }
            var frames=new Queue<byte[]>(new[]{live,reply,first,second});
            var output=new List<byte>();
            string seen="unset";bool loaded=false;
            var result=DirectQuery.Exchange(b=>{frames.Dequeue().CopyTo(b,0);return 64;},
                b=>output.Add(b[0]),()=>false,()=>loaded=true,null,v=>seen=v);
            bool allow=version=="2.5.1";
            var requests=new List<byte>();
            var pending=new Queue<byte[]>(new[]{live,null,live,reply,first,second});
            byte[] snapshot=null;
            try{
                snapshot=PedalWrite.Fetch(buffer=>{
                    var item=pending.Dequeue();
                    if(item==null)throw new TimeoutException();
                    item.CopyTo(buffer,0);
                    return item.Length;
                },q=>requests.Add(q[0]),()=>false,true);
            }catch(InvalidOperationException){if(allow)throw;}
            if(!requests.SequenceEqual(output) || allow!=(snapshot!=null) || (allow && !snapshot.SequenceEqual(first)))
                throw new Exception("pre-write sequence "+version);
            if(seen!=version || loaded!=allow || !output.SequenceEqual(allow?new byte[]{48,3,3}:new byte[]{48}))
                throw new Exception("firmware gate "+version);
            if(!allow && !result.Contains(version==null?"confirmar":version=="2.5.0" || version=="2.0.6"?"incompatível":"não validado"))
                throw new Exception(result);
        }
        foreach(var invalid in new[]{"","2.5","2.5.1.0","2.5.1-beta","02.5.1"})
            if(ControllerInfo.SupportedFirmware(invalid))throw new Exception("invalid version accepted");
        var post=new Queue<byte[]>(new[]{live,first,second});
        var pages=new List<byte>();
        var check=PedalWrite.Fetch(buffer=>{post.Dequeue().CopyTo(buffer,0);return 64;},
            q=>{if(q[0]!=3)throw new Exception("post-write query");pages.Add(q[1]);},()=>false,false);
        if(!check.SequenceEqual(first) || !pages.SequenceEqual(new byte[]{0,1}))throw new Exception("post write");
        int sent=0;
        try{
            PedalWrite.Fetch(buffer=>{
                if(sent==0){live.CopyTo(buffer,0);return 64;}
                System.Threading.Thread.Sleep(50);throw new TimeoutException();
            },q=>sent++,()=>false,true);
            throw new Exception("missing firmware not blocked");
        }catch(InvalidOperationException){if(sent!=1)throw;}
        Console.WriteLine("Pre-write firmware first, delayed response, missing response, no duplicate send, post-write verification OK");
        Console.WriteLine("Firmware gate: older, validated, future, malformed, missing and invalid CRC OK");
    }
    static void Main()
    {
        var known=new ControllerInfo(0x314b,0x012a,0x0200,"Simjack Pedals","TEST1234");
        if(!known.CanWrite("2.5.1") || known.CanWrite(null) || known.CanWrite("2.5.2"))throw new Exception("firmware gate");
        foreach(var other in new[]{
            new ControllerInfo(0x314b,0x012a,0x0201,"Simjack Pedals","TEST1234"),
            new ControllerInfo(0x314b,0x012b,0x0200,"Simjack Pedals","TEST1234"),
            new ControllerInfo(0x314b,0x012a,0x0200,null,"TEST1234"),
            new ControllerInfo(0x314b,0x012a,0x0200,"Other","TEST1234"),
            new ControllerInfo(0x7777,0x012a,0x0200,"Simjack Pedals","TEST1234")})
            if(other.CanQuery || other.CanWrite("2.5.1"))throw new Exception("unknown controller");
        if(new ControllerInfo(0x314b,0x012a,0x0200,"Simjack Pedals",null).CanWrite("2.5.1"))throw new Exception("missing serial");
        Console.WriteLine("Controller compatibility checks OK");
        TestFirmware();WriteTests.Run();RecoveryTests.Run();
        var live=new byte[64];live[0]=2;
        Array.Copy(new byte[]{83,74,65,68},0,live,31,4);
        var first=new byte[64]; first[0]=3;first[62]=6;first[63]=2;
        var second=new byte[64];second[0]=3;second[1]=1;
        // Independent bitwise reference for synthetic data, LSB first.
        int crc=0;
        foreach(byte x in first.Skip(2))
            for(int j=0;j<8;j++)crc=(crc>>1)^(((crc^(x>>j))&1)==1?0xA001:0);
        second[2]=(byte)crc;second[3]=(byte)(crc>>8);
        CheckFirmwareGate(live,first,second);
        Check(new[]{live,first,live,second},2,true);
        Check(new[]{live,second},1,false);
        Check(new[]{new byte[7]},0,false);
        Check(new[]{live},0,false,true);
        second[2]^=1;
        Check(new[]{live,first,second},2,false);
        first[62]=7;
        Check(new[]{live,first},1,false);
        live[31]=0;
        Check(new[]{live},0,false);
        byte[] axes={1,1,128,0,0,255,127};
        if(Joystick.Percent(axes,0)!=100 || Joystick.Percent(axes,1)!=50 || Joystick.Percent(axes,2)!=0)throw new Exception("Z/Y/X");
        axes[1]=255;axes[2]=127;
        if(Joystick.Percent(axes,2)!=100 || Joystick.Percent(axes,1)!=50)throw new Exception("Clutch");
        axes[1]=0;axes[2]=0;
        if(Joystick.Percent(axes,2)!=50)throw new Exception("Clutch midpoint");
        var old=new Pedal{Min=-15000,Max=500,Bottom=3,Top=3,Filter=2};
        var cal=new Calibration(old);
        cal.Sample(-13500);cal.Sample(-13500);
        if(cal.Freeze())throw new Exception("no motion");
        cal.Sample(2000);
        if(!cal.Freeze())throw new Exception("pressed end");
        var shortRange=new Calibration(old);shortRange.Sample(0);shortRange.Sample(600);
        if(!shortRange.Freeze() || shortRange.Result(false,null).Max!=600)throw new Exception("relative limit");
        var brakeCal=new Calibration(old);brakeCal.Sample(-21000);brakeCal.Sample(11400);
        if(!brakeCal.Freeze() || brakeCal.Result(true,90).Limit!=90 || brakeCal.Result(true,null).Limit!=120)
            throw new Exception("brake options");
        cal.Sample(30000);
        var trial=cal.Candidate;
        if(trial.Min!=-13500 || trial.Max!=2000 || trial.Preview(-13450)!=0 || trial.Preview(2000)!=100 ||
           trial.Same(old) || old.Max!=500 || trial.Filter!=2 || trial.Top!=3 || trial.Bottom!=3 ||
           !trial.Points.SequenceEqual(old.Points))throw new Exception("calibration");
        Console.WriteLine("Calibration OK");
        var t=new Travel();
        foreach(int v in new[]{0,1,0,35,97,1})t.Sample(v,v-200);
        if(t.Stage!=1 || t.Low!=-200 || t.High!=-103)throw new Exception("partial");
        t.Sample(98,20);t.Sample(2,-200);
        if(t.Stage!=5)throw new Exception("sweep");
        t.Sample(null,null);
        if(t.Stage!=0 || t.Peak!=null || t.Low!=null)throw new Exception("disconnect");
        foreach(int v in new[]{100,50,0,99})t.Sample(v,null);
        if(t.Stage!=5 || t.High!=null)throw new Exception("reverse");
        t.Reset();
        if(t.Stage!=0 || t.Bottom!=null)throw new Exception("reset");
        Console.WriteLine("Travel OK");
        int[] inputs={-10100,-10000,-7300,3500,21860};
        int[] kg={0,0,10,50,118};
        for(int i=0;i<inputs.Length;i++)if(Math.Round(Pedal.Kg(inputs[i],-10000))!=kg[i])throw new Exception("kg");
        var brake=new Pedal{Min=-10000,Max=17000,Bottom=3,Top=5};
        if(brake.Limit!=95 || brake.Preview(17000)!=100 || brake.Preview(-10000)!=0)throw new Exception("deadzone");
        brake.Target=80;
        if(brake.Preview(11600)!=100 || brake.Preview(11599)>=100)throw new Exception("target");
        brake.Inverted=true;
        if(brake.Preview(11600)!=0)throw new Exception("invert");
        string[] expected={"0,10,20,30,40,50,60,70,80,90,100","0,3,10,22,35,50,65,78,90,97,100","0,32,45,55,63,71,77,84,89,95,100","0,1,4,9,16,25,36,49,64,81,100"};
        for(int i=0;i<4;i++)if(string.Join(",",Pedal.Preset(i))!=expected[i])throw new Exception("preset");
        Console.WriteLine("Load, zones, target, inversion and curves OK");
        Console.WriteLine("7 protocol checks + 3 axis checks passed");
    }
}
