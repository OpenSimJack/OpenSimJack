// Copyright (c) 2026 Deivd Arantes
// SPDX-License-Identifier: GPL-3.0-only
// Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
namespace OpenSimJack.SDK {
    public enum LinkAction { Wait, Connected, Restart, Missing }
    // Both monitors are restarted after verification. A single packet is insufficient.
    public sealed class LinkCheck {
        readonly long start;
        readonly bool allowRestart;
        long? stable;
        int axesAtStart,sensorsAtStart;
        bool done;
        public LinkCheck(long now,bool allowRestart){
            start=now;this.allowRestart=allowRestart;
        }
        public LinkAction Check(long now,bool axes,bool sensors,int axesCount,int sensorCount){
            if(done)return LinkAction.Wait;
            if(axes && sensors){
                if(!stable.HasValue){
                    stable=now;axesAtStart=axesCount;sensorsAtStart=sensorCount;
                }
                if(now-stable.Value>=800 && axesCount!=axesAtStart && sensorCount!=sensorsAtStart){
                    done=true;return LinkAction.Connected;
                }
            }else stable=null;
            if(now-start<6000 || (stable.HasValue && now-start<8000))return LinkAction.Wait;
            done=true;
            return allowRestart && (!axes || !sensors)?LinkAction.Restart:LinkAction.Missing;
        }
    }
}
