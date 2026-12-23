// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using OpenSimJack.SDK;

static class WriteTests {
    static void Reject(Action run){
        try{run();}catch(InvalidOperationException){return;}catch(InvalidDataException){return;}
        throw new Exception("Expected rejection");
    }
    public static void Run(){
        var b=new byte[64];b[0]=3;b[62]=6;b[63]=2;
        for(int i=0;i<3;i++){
            b[47+i]=1;b[44+i]=3;b[38+i]=2;
            for(int j=0;j<=10;j++)b[2+11*i+j]=(byte)(10*j);
            BitConverter.GetBytes((short)(800+i)).CopyTo(b,50+2*i);
            BitConverter.GetBytes((short)(-14000+i)).CopyTo(b,56+2*i);
        }
        var old=(byte[])b.Clone();
        var target=PedalWrite.Plan(b,2,-13566,1973);
        var model=Pedal.Decode(target,2);
        if(model.Min!=-13566 || model.Max!=1973 || !b.SequenceEqual(old))throw new Exception("Clutch");
        for(int i=0;i<64;i++)if(i!=50&&i!=51&&i!=56&&i!=57&&target[i]!=b[i])throw new Exception("Other field");
        Reject(()=>PedalWrite.Plan(b,2,-14000,800));
        Reject(()=>PedalWrite.Plan(b,2,70,0));
        Reject(()=>PedalWrite.Plan(b,2,-33000,1500));
        var file=PedalWrite.Backup("TEST1",b);
        Reject(()=>PedalWrite.DecodeBackup("TEST2",file));
        file[90]^=1;
        Reject(()=>PedalWrite.DecodeBackup("TEST1",file));
        var path=PedalWrite.Save("TEST1",b,Path.GetTempPath());
        var saved=Pedal.Decode(PedalWrite.Load("TEST1",path),2);
        File.Delete(path);
        if(!PedalWrite.Plan(target,2,saved.Min,saved.Max).SequenceEqual(old))throw new Exception("restore");
        var sent=new List<byte[]>();
        PedalWrite.Commit(b,2,-13566,1973,buf=>{buf[0]=4;buf[1]=(byte)(sent.Count-1);return 2;},sent.Add);
        if(sent.Count!=2 || sent[0][0]!=4 || sent[1][0]!=4 || sent[1][1]!=1 || sent[1].Skip(4).Any(x=>x!=0))throw new Exception("pages");
        sent[0][0]=sent[1][0]=3;
        var check=new ConfigReader();check.Accept(sent[0],0);check.Accept(sent[1],1);
        if(!check.Valid || !target.SequenceEqual(sent[0]))throw new Exception("CRC");
        sent.Clear();
        Reject(()=>PedalWrite.Commit(b,2,-13566,1973,buf=>{buf[0]=4;buf[1]=1;return 2;},sent.Add));
        if(sent.Count!=1)throw new Exception("unexpected retry");
        for(int i=0;i<3;i++){
            int offset=new[]{54,52,50}[i];
            var expected=PedalWrite.Plan(b,i,-12500,3000);
            for(int j=0;j<64;j++)
                if(b[j]!=expected[j] && j!=offset && j!=offset+1 && j!=offset+6 && j!=offset+7)
                    throw new Exception("Changed adjacent field");
            var selected=Pedal.Decode(expected,i);
            if(selected.Min!=-12500 || selected.Max!=3000)throw new Exception("Axis order");
            sent.Clear();
            PedalWrite.Commit(b,i,-12500,3000,buf=>{buf[0]=4;buf[1]=(byte)(sent.Count-1);return 2;},sent.Add);
            sent[0][0]=sent[1][0]=3;
            var verify=new ConfigReader();verify.Accept(sent[0],0);verify.Accept(sent[1],10);
            if(!verify.Valid || !expected.SequenceEqual(sent[0]))throw new Exception("Write mismatch");
            var uncalibrated=(byte[])b.Clone();
            uncalibrated[49-i]=0;
            Reject(()=>PedalWrite.Plan(uncalibrated,i,-12500,3000));
        }
        for(int axis=0;axis<3;axis++){
            int ch=2-axis;
            for(int type=0;type<5;type++){
                var edit=Pedal.Decode(b,axis);
                edit.Top=4;edit.Bottom=6;edit.Filter=5;edit.Type=type;
                edit.Points=Pedal.Preset(type==4?0:type);
                if(type==4)edit.Points[7]=66;
                var planned=PedalWrite.Plan(b,axis,edit.Min,edit.Max,edit);
                if(!Pedal.Decode(planned,axis).Same(edit))throw new Exception("Settings mismatch");
                for(int j=0;j<64;j++){
                    if((j>=2+ch*11 && j<13+ch*11) || j==35+ch || j==38+ch || j==41+ch || j==44+ch)continue;
                    if(planned[j]!=b[j])throw new Exception("Unexpected field "+j);
                }
                sent.Clear();
                PedalWrite.Commit(b,axis,edit.Min,edit.Max,buf=>{buf[0]=4;buf[1]=(byte)(sent.Count-1);return 2;},sent.Add,edit);
                if(sent.Count!=2)throw new Exception("Extra transaction");
                sent[0][0]=sent[1][0]=3;
                var crc=new ConfigReader();crc.Accept(sent[0],0);crc.Accept(sent[1],1);
                if(!crc.Valid || !sent[0].SequenceEqual(planned))throw new Exception("Settings CRC");
            }
            var bad=Pedal.Decode(b,axis);
            bad.Inverted=true;
            Reject(()=>PedalWrite.Plan(b,axis,bad.Min,bad.Max,bad));
            bad.Filter=6;Reject(()=>PedalWrite.Plan(b,axis,bad.Min,bad.Max,bad));
            bad.Filter=1;bad.Top=97;Reject(()=>PedalWrite.Plan(b,axis,bad.Min,bad.Max,bad));
            bad.Top=2;bad.Points[0]=101;Reject(()=>PedalWrite.Plan(b,axis,bad.Min,bad.Max,bad));
        }
        Console.WriteLine("15 settings round trips, 2 pages each, CRC and isolation OK");
        var batch=Enumerable.Range(0,3).Select(i=>Pedal.Decode(b,i)).ToArray();
        Reject(()=>PedalWrite.PlanProfile(b,batch));
        for(int i=0;i<3;i++){
            batch[i].Min=-30000;batch[i].Max=18000;
            batch[i].Filter=3;batch[i].Bottom=5;
            batch[i].Type=i+1;batch[i].Points=Pedal.Preset(i+1);
        }
        batch[1].Target=90;
        var plannedAll=PedalWrite.PlanProfile(b,batch);
        sent.Clear();
        PedalWrite.CommitProfile(b,batch,buf=>{buf[0]=4;buf[1]=(byte)(sent.Count-1);return 2;},sent.Add);
        if(sent.Count!=2)throw new Exception("Repeated write");
        sent[0][0]=sent[1][0]=3;
        var full=new ConfigReader();full.Accept(sent[0],0);full.Accept(sent[1],1);
        if(!full.Valid || !sent[0].SequenceEqual(plannedAll))throw new Exception("Batch CRC");
        for(int i=0;i<3;i++){
            var initial=Pedal.Decode(b,i);
            var got=Pedal.Decode(plannedAll,i);
            if(initial.Min!=got.Min || (i!=1 && initial.Max!=got.Max) || (i==1 && got.Limit!=90) ||
                got.Filter!=3 || got.Bottom!=5 || !got.Points.SequenceEqual(batch[i].Points))throw new Exception("Batch");
        }
        sent.Clear();
        batch[2].Points[9]=101;
        Reject(()=>PedalWrite.CommitProfile(b,batch,buf=>0,sent.Add));
        if(sent.Count!=0)throw new Exception("Partial write");
        Console.WriteLine("Batch: one transaction, 90 kg, ADC preserved, invalid last channel blocked before send");
        var brake=new Pedal{Min=-21272,Max=6154,Bottom=3};
        var local=brake.Copy();local.Target=100;
        if(local.MaximumForWrite(1)!=5728)throw new Exception("100 kg");
        Reject(()=>local.MaximumForWrite(0));
        local.Top=5;
        if(local.MaximumForWrite(1)!=7149)throw new Exception("New upper zone");
        brake.Top=5;
        local.Target=200;
        Reject(()=>local.MaximumForWrite(1));
        for(int top=0;top<=10;top++){
            local.Top=brake.Top=top;
            for(int kg10=20;kg10<=1800;kg10++){
                local.Target=kg10/10.0;
                var result=brake.Copy();
                result.Max=local.MaximumForWrite(1);
                if(Math.Abs(result.Limit-local.Target.Value)>0.0001)throw new Exception("kg round trip");
            }
        }
        Console.WriteLine("All channels, preserved fields, CRC and 19591 brake conversions OK");
        Console.WriteLine("Clutch bounds, CRC, ACK, backup, restore, wrong device, corruption OK");
    }
}





