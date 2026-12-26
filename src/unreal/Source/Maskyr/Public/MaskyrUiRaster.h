#pragma once
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <vector>

// The interface's icons and rounded corners, drawn at the size they are shown (#355, #356). Each is a
// coverage mask, one byte a pixel, smoothed over one pixel at its edges; the screen gives it a colour.
namespace MaskyrUi
{
    enum class Icon:int{None,Door,Enter,Window,Leap,Climb,Hang,Drop,Pulley,Hand,Throw,Chair,Bed,Talk,Leave,Blade,Shield,Lock,Wait,Key,Count};

    namespace Shape
    {
        struct Point{double X=0.,Y=0.;};
        inline double Length(double X,double Y){return std::sqrt(X*X+Y*Y);}
        // Distances are negative inside, in the unit square with y downward.
        inline double Stroke(Point P,Point A,Point B,double Half)
        {
            const double X=B.X-A.X,Y=B.Y-A.Y,Long=X*X+Y*Y;
            const double At=Long>0.?std::clamp(((P.X-A.X)*X+(P.Y-A.Y)*Y)/Long,0.,1.):0.;
            return Length(P.X-A.X-X*At,P.Y-A.Y-Y*At)-Half;
        }
        inline double Disc(Point P,Point Centre,double Radius){return Length(P.X-Centre.X,P.Y-Centre.Y)-Radius;}
        inline double Ring(Point P,Point Centre,double Radius,double Half){return std::fabs(Disc(P,Centre,Radius))-Half;}
        inline double Box(Point P,Point Centre,double HalfX,double HalfY,double Round)
        {
            const double X=std::fabs(P.X-Centre.X)-HalfX+Round,Y=std::fabs(P.Y-Centre.Y)-HalfY+Round;
            return Length(std::max(X,0.),std::max(Y,0.))+std::min(std::max(X,Y),0.)-Round;
        }
        inline double Frame(Point P,Point Centre,double HalfX,double HalfY,double Round,double Half)
        {return std::fabs(Box(P,Centre,HalfX,HalfY,Round))-Half;}
        inline double Triangle(Point P,Point A,Point B,Point C)
        {
            const Point V[3]={A,B,C};
            double Nearest=1e9;bool bInside=true;
            const double Turn=(B.X-A.X)*(C.Y-A.Y)-(B.Y-A.Y)*(C.X-A.X);
            for(int I=0;I<3;++I)
            {
                const Point& From=V[I];const Point& To=V[(I+1)%3];
                Nearest=std::min(Nearest,Stroke(P,From,To,0.));
                bInside&=((To.X-From.X)*(P.Y-From.Y)-(To.Y-From.Y)*(P.X-From.X))*Turn>=0.;
            }
            return bInside?-Nearest:Nearest;
        }
        // A shaft with a solid head at its far end.
        inline double Arrow(Point P,Point From,Point To,double Half,double Head)
        {
            const double X=To.X-From.X,Y=To.Y-From.Y,Long=std::max(1e-6,Length(X,Y));
            const Point Ahead{X/Long,Y/Long},Neck{To.X-Ahead.X*Head,To.Y-Ahead.Y*Head};
            const Point Left{Neck.X-Ahead.Y*Head*.75,Neck.Y+Ahead.X*Head*.75},Right{Neck.X+Ahead.Y*Head*.75,Neck.Y-Ahead.X*Head*.75};
            return std::min(Stroke(P,From,Neck,Half),Triangle(P,To,Left,Right)-.01);
        }
        inline double Draw(Icon Which,Point P)
        {
            constexpr double W=.052;
            const auto Or=[](double A,double B){return std::min(A,B);};
            const auto Line=[&](double X0,double Y0,double X1,double Y1){return Stroke(P,{X0,Y0},{X1,Y1},W);};
            switch(Which)
            {
                case Icon::Door:
                    return Or(Frame(P,{.5,.5},.25,.39,.09,W),Disc(P,{.63,.52},.065));
                case Icon::Enter:
                    return Or(Or(Line(.50,.13,.83,.13),Or(Line(.83,.13,.83,.87),Line(.83,.87,.50,.87))),Arrow(P,{.10,.5},{.64,.5},W,.22));
                case Icon::Window:
                    return Or(Frame(P,{.5,.5},.32,.38,.06,W),Or(Line(.5,.14,.5,.86),Line(.20,.46,.80,.46)));
                case Icon::Leap:
                {
                    // Up over the sill and down the far side.
                    const Point At[5]={{.13,.74},{.24,.42},{.45,.27},{.66,.36},{.76,.56}};
                    double Way=Arrow(P,At[3],{.85,.80},W,.22);
                    for(int I=0;I<3;++I)Way=Or(Way,Stroke(P,At[I],At[I+1],W));
                    return Or(Way,Line(.16,.90,.52,.90));
                }
                case Icon::Climb:
                    return Or(Or(Line(.16,.20,.84,.20),Arrow(P,{.5,.88},{.5,.31},W,.24)),Line(.16,.20,.16,.36));
                case Icon::Hang:
                    // Arms up to the ledge, the head between them.
                    return Or(Or(Line(.12,.15,.88,.15),Or(Line(.24,.18,.40,.54),Line(.76,.18,.60,.54))),
                        Or(Disc(P,{.5,.37},.095),Or(Or(Line(.40,.54,.60,.54),Line(.5,.54,.5,.68)),Or(Line(.5,.68,.37,.88),Line(.5,.68,.63,.88)))));
                case Icon::Drop:
                    return Or(Arrow(P,{.5,.10},{.5,.72},W,.24),Line(.18,.88,.82,.88));
                case Icon::Pulley:
                    return Or(Or(Ring(P,{.5,.31},.17,W),Disc(P,{.5,.31},.05)),
                        Or(Or(Line(.5,.11,.5,.15),Line(.33,.31,.33,.68)),Or(Line(.67,.31,.67,.86),Box(P,{.33,.79},.14,.12,.03))));
                case Icon::Hand:
                    // An open palm with four fingers and a thumb.
                    return Or(Or(Box(P,{.52,.68},.21,.20,.10),Or(Line(.36,.60,.36,.24),Line(.47,.56,.47,.14))),
                        Or(Or(Line(.58,.56,.58,.16),Line(.69,.60,.69,.27)),Stroke(P,{.34,.74},{.17,.52},W*1.15)));
                case Icon::Throw:
                    return Or(Arrow(P,{.34,.66},{.86,.18},W,.24),Or(Disc(P,{.21,.79},.12),Or(Line(.46,.84,.68,.72),Line(.12,.52,.22,.38))));
                case Icon::Chair:
                    return Or(Or(Line(.28,.12,.28,.88),Line(.28,.54,.74,.54)),Or(Line(.74,.54,.74,.88),Line(.28,.28,.48,.28)));
                case Icon::Bed:
                    return Or(Or(Line(.12,.22,.12,.82),Line(.12,.64,.88,.64)),Or(Line(.88,.46,.88,.82),
                        Or(Box(P,{.29,.50},.09,.065,.04),Box(P,{.64,.50},.23,.085,.05))));
                case Icon::Talk:
                {
                    double Bubble=Or(Frame(P,{.5,.43},.37,.27,.16,W),Triangle(P,{.27,.66},{.45,.68},{.23,.91})-.01);
                    for(double X:{.34,.50,.66})Bubble=Or(Bubble,Disc(P,{X,.43},.055));
                    return Bubble;
                }
                case Icon::Leave:
                    return Or(Or(Line(.46,.13,.17,.13),Or(Line(.17,.13,.17,.87),Line(.17,.87,.46,.87))),Arrow(P,{.36,.5},{.92,.5},W,.22));
                case Icon::Blade:
                    return Or(Or(Triangle(P,{.90,.10},{.33,.52},{.48,.67})-.01,Stroke(P,{.27,.47},{.53,.73},W)),
                        Or(Stroke(P,{.38,.62},{.18,.82},W*1.1),Disc(P,{.15,.85},.075)));
                case Icon::Shield:
                    return Or(Or(Line(.19,.18,.5,.10),Line(.5,.10,.81,.18)),Or(Or(Line(.19,.18,.21,.50),Line(.81,.18,.79,.50)),
                        Or(Or(Line(.21,.50,.5,.89),Line(.79,.50,.5,.89)),Line(.5,.28,.5,.66))));
                case Icon::Lock:
                    return Or(std::max(Box(P,{.5,.67},.28,.22,.06),-Or(Disc(P,{.5,.63},.065),Line(.5,.63,.5,.75)+.02)),
                        Or(std::max(Ring(P,{.5,.36},.18,W),P.Y-.37),Or(Line(.32,.36,.32,.48),Line(.68,.36,.68,.48))));
                case Icon::Wait:
                    return Or(Or(Line(.24,.11,.76,.11),Line(.24,.89,.76,.89)),
                        Or(Or(Line(.29,.14,.50,.50),Line(.71,.14,.50,.50)),Or(Or(Line(.50,.50,.29,.86),Line(.50,.50,.71,.86)),
                            Triangle(P,{.5,.54},{.28,.87},{.72,.87}))));
                case Icon::Key:
                    return Or(Or(Ring(P,{.30,.50},.17,W),Line(.47,.50,.89,.50)),Or(Line(.86,.50,.86,.70),Line(.70,.50,.70,.65)));
                default:return 1.;
            }
        }
    }

    // Size by Size bytes, by rows from the top.
    inline std::vector<uint8_t> Render(Icon Which,int Size)
    {
        std::vector<uint8_t> Out(Size>0?static_cast<size_t>(Size)*Size:0);
        for(int Y=0;Y<Size;++Y)
            for(int X=0;X<Size;++X)
            {
                const double Away=Shape::Draw(Which,{(X+.5)/Size,(Y+.5)/Size})*Size;
                Out[static_cast<size_t>(Y)*Size+X]=static_cast<uint8_t>(std::lround(std::clamp(.5-Away,0.,1.)*255.));
            }
        return Out;
    }
    // The top left quarter of a disc, or of a ring this many pixels wide, its centre at the far corner.
    // The other three corners are the same picture mirrored.
    inline std::vector<uint8_t> Corner(int Radius,double Ring=0.)
    {
        std::vector<uint8_t> Out(Radius>0?static_cast<size_t>(Radius)*Radius:0);
        for(int Y=0;Y<Radius;++Y)
            for(int X=0;X<Radius;++X)
            {
                const double Away=Shape::Length(Radius-X-.5,Radius-Y-.5)-Radius;
                double Cover=std::clamp(.5-Away,0.,1.);
                if(Ring>0.)Cover-=std::clamp(.5-(Away+Ring),0.,1.);
                Out[static_cast<size_t>(Y)*Radius+X]=static_cast<uint8_t>(std::lround(std::clamp(Cover,0.,1.)*255.));
            }
        return Out;
    }
}
