// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;
using System.Threading;
using System.Threading.Tasks;

namespace OpenSimJack.Plugin {
    // Session transitions run on the UI dispatcher. Workers never wait for the UI.
    internal sealed class UsbSessionManager {
        CancellationTokenSource source;
        public Task Completion { get; private set; } = Task.CompletedTask;
        public bool Active => source!=null && !source.IsCancellationRequested;

        public void Stop(){
            var old=source;
            source=null;
            if(old==null)return;
            old.Cancel();
            Completion.ContinueWith(t=>old.Dispose(),TaskScheduler.Default);
        }

        public void Start(CancellationToken lifetime,Task operation,Func<CancellationToken,bool,Task> watch){
            Stop();
            source=CancellationTokenSource.CreateLinkedTokenSource(lifetime);
            Completion=Run(Completion,operation,source.Token,watch);
        }

        static async Task Run(Task previous,Task operation,CancellationToken token,Func<CancellationToken,bool,Task> watch){
            try{await Task.WhenAll(previous,operation).ConfigureAwait(false);}
            catch(Exception){ /* The operation owner reports failures. Wait for both handles to drain. */ }
            if(token.IsCancellationRequested)return;
            await Task.WhenAll(watch(token,false),watch(token,true)).ConfigureAwait(false);
        }
    }
}
