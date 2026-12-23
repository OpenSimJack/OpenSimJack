// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
using System;

namespace OpenSimJack.SDK {
    public sealed class Calibration {
        public const int DurationMs=15000;
        public readonly Pedal Candidate;
        public bool Started {get;private set;}
        // Ignore idle jitter for completion. Keep every sample for the actual extrema.
        public const int MinimumSpan=500;
        public bool Moved=>Started && Candidate.Max-Candidate.Min>=MinimumSpan;
        public bool Ready=>Moved;
        public bool Frozen {get;private set;}
        public double Peak=>Pedal.Kg(Candidate.Max,Candidate.Min);
        public Calibration(Pedal previous){
            Candidate=previous.Copy();
            Candidate.Target=null;
        }
        public void Sample(int raw){
            if(Frozen || raw<short.MinValue || raw>short.MaxValue)return;
            if(!Started){Candidate.Min=Candidate.Max=raw;Started=true;}
            Candidate.Min=Math.Min(Candidate.Min,raw);
            Candidate.Max=Math.Max(Candidate.Max,raw);
        }
        public bool Freeze(){
            if(Ready)Frozen=true;
            return Frozen;
        }
        public Pedal Result(bool brake,double? previousLoad){
            if(!Frozen)throw new InvalidOperationException("Finalize a captura primeiro.");
            var p=Candidate.Copy();
            if(brake){
                p.Target=previousLoad??Peak;
                p.Max=p.MaximumForWrite(1);
                p.Target=null;
            }
            if(p.Max-p.Min<MinimumSpan)throw new InvalidOperationException("Faixa incompatível com a gravação. Repita a captura.");
            return p;
        }
    }
}
