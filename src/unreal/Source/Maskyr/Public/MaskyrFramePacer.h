#pragma once
#include <algorithm>
#include <cmath>

// Cosmetic pacing of authoritative frames. Frames are sent one per tick but arrive unevenly: a
// Windows timer alone delivers them 31 and 47 ms apart. Shown on arrival, everything moving
// speeds up and slows down with them.
namespace MaskyrPresentationMath
{
    struct FramePacer
    {
        static constexpr double TickSeconds=1./30.,MaxHold=.1,Stall=.5;
        // Arrival minus tick time of the quickest frames: the two clocks' difference plus the transit.
        double Offset=0.;
        // How long a quick frame is held back so that a late one still makes its turn.
        double Hold=0.;
        double LastArrival=0.,LastShow=0.;
        int LastTick=-1;
        void Clear(){*this=FramePacer();}
        // Call once for each frame as it arrives, in order; returns when to show it, never before now.
        double Arrived(int Tick,double Now)
        {
            const double Transit=Now-Tick*TickSeconds;
            // A new match, a stall, or so far behind that holding cannot help: take the clock afresh.
            if(LastTick<0||Tick<=LastTick||Now-LastArrival>Stall||Transit-Offset>MaxHold){Offset=Transit;Hold=0.;if(Tick<=LastTick)LastShow=0.;}
            else
            {
                const double Since=Now-LastArrival;
                // The estimate creeps later, so a server or a clock running a little slow is followed.
                Offset=std::min(Offset+Since*.005,Transit);
                // Hold as much as the latest frames were late, easing off over several seconds.
                Hold=std::min(MaxHold,std::max(Hold*std::exp(-Since/8.),Transit-Offset));
            }
            LastArrival=Now;LastTick=Tick;
            LastShow=std::max({Now,LastShow,std::min(Offset+Tick*TickSeconds+Hold,Now+MaxHold)});
            return LastShow;
        }
    };
}
