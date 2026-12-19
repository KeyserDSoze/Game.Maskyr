#pragma once
#include <algorithm>
#include <array>
#include <cmath>

namespace MaskyrPresentationMath
{
    // Retarget from the currently visible mixture. The fixed budget bounds
    // pose extraction during rapid changes. A full mixer asks the caller to
    // retry its latest request after the current fade completes.
    class PoseBlend
    {
    public:
        static constexpr int Capacity=4;
        void Reset()
        {
            Weights.fill(0.); Start.fill(0.); Used.fill(false);
            Destination=-1; Elapsed=Duration=0.;
        }
        int Begin(double Seconds)
        {
            if(!std::isfinite(Seconds)||Seconds<0.)return -1;
            if(Destination<0||Seconds==0.)
            {
                Reset(); Destination=0; Used[0]=true; Weights[0]=Start[0]=1.;
                return 0;
            }
            int Slot=-1;
            for(int I=0;I<Capacity;++I)
                if(!Used[I]||Weights[I]==0.){Slot=I;break;}
            if(Slot<0)return -1;
            Start=Weights;
            Start[Slot]=Weights[Slot]=0.; Used[Slot]=true;
            Destination=Slot; Elapsed=0.; Duration=std::min(Seconds,.6);
            return Slot;
        }
        void Step(double Seconds)
        {
            if(Destination<0||Duration<=0.||!std::isfinite(Seconds)||Seconds<=0.)return;
            Elapsed=std::min(Duration,Elapsed+Seconds);
            const double T=Elapsed/Duration;
            const double Ease=T*T*(3.-2.*T);
            for(int I=0;I<Capacity;++I)Weights[I]=Start[I]*(1.-Ease);
            Weights[Destination]+=Ease;
            if(Elapsed>=Duration)
            {
                for(int I=0;I<Capacity;++I)Used[I]=I==Destination;
                Duration=0.;
            }
        }
        int Target()const{return Destination;}
        bool Active(int I)const{return I>=0&&I<Capacity&&Used[I];}
        double Weight(int I)const{return Active(I)?Weights[I]:0.;}
    private:
        std::array<double,Capacity> Weights{},Start{};
        std::array<bool,Capacity> Used{};
        int Destination=-1;
        double Elapsed=0.,Duration=0.;
    };
}
