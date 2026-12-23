// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Threading.Tasks;

namespace OpenSimJack.Plugin {
 internal sealed class UsbOperationManager {
    public Task Completion {get;private set;}=Task.CompletedTask;
    public async Task<T> Run<T>(Task monitors,Func<T> execute,Func<bool> expired,Action update,Func<string> timeout){
        if(!Completion.IsCompleted)throw new InvalidOperationException("USB busy");
        var work=Task.Run(async ()=>{
            await monitors.ConfigureAwait(false);
            if(expired())throw new TimeoutException();
            return execute();
        });
        Completion=work;
        while(!work.IsCompleted && !expired()){
            update();
            await Task.WhenAny(work,Task.Delay(80));
        }
        if(expired()){
            _=work.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
            throw new TimeoutException(timeout());
        }
        return await work;
    }
 }
}
