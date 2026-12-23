// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using OpenSimJack.SDK;
class RecoveryTests {
 static void Check(bool enabled,int silence,bool deny,bool invalid,bool cancel,int expected,int reads,string match){
    int r=0,a=0;
    var result=Recovery.Verify(enabled,()=>{
        r++;
        if(invalid)throw new InvalidOperationException("CRC");
        if(r<=silence)throw new Recovery.Silent();
        return "OK";
    },()=>{a++;return deny?"denied":null;},()=>cancel,n=>{});
    if(!result.Contains(match)||a!=expected||r!=reads)throw new Exception(result+" "+a+" "+r);
 }
 public static void Run(){
    Check(true,0,false,false,false,0,1,"OK");
    Check(true,2,false,false,false,0,3,"OK");
    Check(true,3,false,false,false,1,4,"OK");
    Check(false,9,false,false,false,0,5,"ACK");
    Check(true,9,false,false,false,1,8,"ACK");
    Check(true,9,true,false,false,1,3,"denied");
    Check(true,9,false,true,false,0,1,"CRC");
    Check(true,9,false,false,true,0,0,"interrompida");
    var link=new LinkCheck(0,true);
    if(link.Check(0,false,true,0,1)!=LinkAction.Wait ||
       link.Check(5999,false,true,0,90)!=LinkAction.Wait ||
       link.Check(6000,false,true,0,91)!=LinkAction.Restart ||
       link.Check(13000,false,true,0,200)!=LinkAction.Wait)throw new Exception("MI00 timeout / retry");
    link=new LinkCheck(0,false);
    if(link.Check(6000,false,true,0,1)!=LinkAction.Missing)throw new Exception("Duplicate restart");
    link=new LinkCheck(0,true);
    if(link.Check(200,true,true,1,1)!=LinkAction.Wait ||
       link.Check(1100,true,true,1,60)!=LinkAction.Wait ||
       link.Check(1200,false,true,1,61)!=LinkAction.Wait ||
       link.Check(1800,true,true,2,67)!=LinkAction.Wait ||
       link.Check(2700,true,true,20,70)!=LinkAction.Connected)throw new Exception("Stale or delayed axes");
    link=new LinkCheck(0,true);
    if(link.Check(6000,true,false,200,0)!=LinkAction.Restart)throw new Exception("Missing sensors");
    Console.WriteLine("MI00 loss, MI01 loss, one restart, stale samples and delayed reconnect OK");
    Console.WriteLine("8 recovery scenarios OK");
 }
}


