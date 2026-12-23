// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Threading;
using System.Threading.Tasks;
using OpenSimJack.Plugin;
using OpenSimJack.SDK;

class SessionChecks {
    static void Require(bool ok){if(!ok)throw new Exception("USB lifecycle check failed");}
    static void Main(){
        var manager=new UsbSessionManager();
        var lifetime=new CancellationTokenSource();
        var first=new TaskCompletionSource<bool>();
        int opened=0;
        Func<CancellationToken,bool,Task> watch=(token,sensor)=>{
            Interlocked.Increment(ref opened);
            return first.Task;
        };
        manager.Start(lifetime.Token,Task.CompletedTask,watch);
        Require(opened==2);
        for(int i=0;i<30;i++)manager.Start(lifetime.Token,Task.CompletedTask,watch);
        Require(opened==2);
        first.SetResult(true);
        Require(manager.Completion.Wait(3000) && opened==4);
        manager.Stop();

        var operations=new UsbOperationManager();
        var gate=new TaskCompletionSource<bool>();
        int sends=0;
        var pending=operations.Run(gate.Task,()=>Interlocked.Increment(ref sends),()=>false,()=>{},()=>"timeout");
        Require(sends==0);
        manager.Start(lifetime.Token,operations.Completion,watch);
        manager.Stop();
        gate.SetResult(true);
        Require(pending.Result==1 && manager.Completion.Wait(3000) && opened==4);
        var fault=new UsbFault();
        DirectQuery.Exchange(b=>1,b=>{},()=>false,fault:fault);
        Require(fault.Code==UsbError.INVALID_REPORT);
        DirectQuery.Exchange(b=>64,b=>{},()=>true,fault:fault);
        Require(fault.Code==UsbError.CANCELLED);
        Console.WriteLine("30 rapid transitions, exclusive operation, hidden write and typed errors OK");
    }
}
