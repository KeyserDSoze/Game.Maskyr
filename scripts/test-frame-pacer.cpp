#include "../src/unreal/Source/Maskyr/Public/MaskyrFramePacer.h"
#include <cassert>
#include <cmath>
#include <cstdio>
#include <algorithm>
#include <vector>

using MaskyrPresentationMath::FramePacer;

// When each tick reaches the client: sent at `period`, delayed by a repeatable pseudo-random amount.
static std::vector<double> Arrivals(int Count,double Period,double Jitter,double Grid=0.)
{
    std::vector<double> Out;unsigned Seed=12345;double Last=0.;
    for(int I=0;I<Count;++I)
    {
        Seed=Seed*1103515245u+12345u;
        double At=5.+I*Period+.02+Jitter*((Seed>>16)%1000)/1000.;
        if(Grid>0.)At=std::ceil(At/Grid)*Grid;
        At=std::max(At,Last);Last=At;Out.push_back(At);
    }
    return Out;
}
struct Result{double Shortest=1e9,Longest=0.,Delay=0.,Slowest=1e9,Fastest=0.;};
// Shows the frames at the pacer's times and draws a 5 m/s runner as the client does: each frame
// restarts a blend from where the body is drawn to the newest position.
static Result Run(const std::vector<double>& Arrived,bool Paced,int Warmup=90)
{
    FramePacer Pacer;std::vector<double> Show;
    for(size_t I=0;I<Arrived.size();++I)
        Show.push_back(Paced?Pacer.Arrived(static_cast<int>(I)+1,Arrived[I]):Arrived[I]);
    Result R;
    for(size_t I=Warmup;I<Show.size();++I)
    {
        assert(Show[I]>=Arrived[I]-1e-9&&Show[I]>=Show[I-1]-1e-9);
        R.Shortest=std::min(R.Shortest,Show[I]-Show[I-1]);
        R.Longest=std::max(R.Longest,Show[I]-Show[I-1]);
        R.Delay=std::max(R.Delay,Show[I]-Arrived[I]);
    }
    const double Frame=1./240.;
    double Drawn=0.,From=0.,To=0.,Elapsed=0.,Duration=0.,Smoothed=0.;size_t Next=0;int Previous=0;
    for(double Now=Show.front();Now<Show.back();Now+=Frame)
    {
        while(Next<Show.size()&&Show[Next]<=Now)
        {
            const int Tick=static_cast<int>(Next)+1,Gap=std::max(1,Tick-Previous);Previous=Tick;++Next;
            From=Drawn;To=Tick*5./30.;Elapsed=0.;Duration=Gap/30.+.025;
        }
        const double Before=Drawn;
        Elapsed=std::min(Duration,Elapsed+Frame);
        Drawn=From+(To-From)*(Duration>0.?Elapsed/Duration:1.);
        // What the eye follows is the pace over about a tenth of a second.
        Smoothed+=((Drawn-Before)/Frame-Smoothed)*(1.-std::exp(-Frame/.05));
        if(Next>static_cast<size_t>(Warmup)){R.Slowest=std::min(R.Slowest,Smoothed);R.Fastest=std::max(R.Fastest,Smoothed);}
    }
    return R;
}

int main()
{
    // A steady connection is shown as it arrives.
    {
        const Result R=Run(Arrivals(600,1./30.,0.),true);
        assert(R.Delay<.004);
        assert(R.Shortest>.030&&R.Longest<.037);
    }
    // The server's timer on Windows: 33 ms asked, delivered on a 15.6 ms grid.
    {
        const auto A=Arrivals(600,.033,0.,.015625);
        const Result Raw=Run(A,false),Paced=Run(A,true);
        std::printf("windows timer: raw %.3f-%.3f s %.2f-%.2f m/s, paced %.3f-%.3f s %.2f-%.2f m/s delay %.3f\n",
            Raw.Shortest,Raw.Longest,Raw.Slowest,Raw.Fastest,Paced.Shortest,Paced.Longest,Paced.Slowest,Paced.Fastest,Paced.Delay);
        std::fflush(stdout);
        assert(Raw.Longest>.045);
        assert(Paced.Shortest>.029&&Paced.Longest<.038);
        assert(Paced.Delay<.022);
        assert(Paced.Slowest>4.7&&Paced.Fastest<5.4);
    }
    // A network with up to 30 ms of jitter.
    {
        const auto A=Arrivals(900,1./30.,.030);
        const Result Raw=Run(A,false),Paced=Run(A,true);
        std::printf("jitter: raw %.3f-%.3f s %.2f-%.2f m/s, paced %.3f-%.3f s %.2f-%.2f m/s delay %.3f\n",
            Raw.Shortest,Raw.Longest,Raw.Slowest,Raw.Fastest,Paced.Shortest,Paced.Longest,Paced.Slowest,Paced.Fastest,Paced.Delay);
        std::fflush(stdout);
        assert(Paced.Shortest>.027&&Paced.Longest<.042);
        assert(Paced.Delay<.042);
        assert(Paced.Slowest>4.6&&Paced.Fastest<5.5);
        assert(Paced.Fastest-Paced.Slowest<(Raw.Fastest-Raw.Slowest)*.4);
    }
    // A server a little slow, over a minute: the pacing never builds up a lasting delay.
    {
        const auto A=Arrivals(1800,1./29.7,.004);
        FramePacer Pacer;double Delay=0.;
        for(size_t I=0;I<A.size();++I)
        {
            const double Show=Pacer.Arrived(static_cast<int>(I)+1,A[I]);
            assert(Show>=A[I]-1e-9&&Show-A[I]<=.101);
            if(I>90)Delay+=Show-A[I];
        }
        assert(Delay/(A.size()-91)<.06);
    }
    // A stall: the backlog is shown at once and the pace recovers.
    {
        auto A=Arrivals(600,1./30.,0.);
        for(int I=300;I<320;++I)A[I]=A[320];
        FramePacer Pacer;double Last=0.;
        for(size_t I=0;I<A.size();++I)
        {
            const double Show=Pacer.Arrived(static_cast<int>(I)+1,A[I]);
            assert(Show>=A[I]-1e-9&&Show>=Last&&Show-A[I]<=.101);
            if(I>=300&&I<310)assert(Show-A[I]<.001);
            if(I>500)assert(Show-A[I]<.02);
            Last=Show;
        }
    }
    // A new match starts its ticks over: nothing of the old clock is kept.
    {
        FramePacer Pacer;
        for(int Tick=1;Tick<100;++Tick)Pacer.Arrived(Tick,5.+Tick/30.);
        assert(std::abs(Pacer.Arrived(1,100.)-100.)<1e-9);
    }
    std::puts("frame pacer: ok");
    return 0;
}
