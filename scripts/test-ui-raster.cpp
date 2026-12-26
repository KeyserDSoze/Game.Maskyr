#include "MaskyrUiRaster.h"
#include <cassert>
#include <cstdio>
#include <cstdlib>
#include <set>

using namespace MaskyrUi;

int main(int Count,char** Arguments)
{
    for(const int Size:{20,32,48,96})
    {
        std::set<std::vector<uint8_t>> Seen;
        for(int I=1;I<static_cast<int>(Icon::Count);++I)
        {
            const auto Mask=Render(static_cast<Icon>(I),Size);
            assert(Mask.size()==static_cast<size_t>(Size)*Size);
            int Solid=0,Soft=0;
            for(int Y=0;Y<Size;++Y)
                for(int X=0;X<Size;++X)
                {
                    const int A=Mask[static_cast<size_t>(Y)*Size+X];
                    Solid+=A>=200;Soft+=A>10&&A<200;
                    // Clear of the edges, so nothing is cut off.
                    if(X==0||Y==0||X==Size-1||Y==Size-1)assert(A<40);
                }
            // Enough ink to be read, not so much as to be a blot, and smoothed rather than stepped.
            assert(Solid>Size*Size/20&&Solid<Size*Size*7/10);
            assert(Soft>Size/2);
            Seen.insert(Mask);
        }
        assert(Seen.size()==static_cast<size_t>(Icon::Count)-1);
    }
    assert(Render(Icon::None,16)==std::vector<uint8_t>(256,0));
    const int R=16;
    const auto Disc=Corner(R),Ring=Corner(R,2.);
    assert(Disc[0]==0&&Disc[R*R-1]==255&&Disc[R-1]<255&&Disc[(R-1)*R]<255);
    for(int Y=0;Y<R;++Y)
        for(int X=1;X<R;++X)assert(Disc[Y*R+X]>=Disc[Y*R+X-1]&&Disc[Y*R+X]==Disc[X*R+Y]);
    // A ring is solid at its rim and empty at its middle.
    assert(Ring[R*R-1]==0&&Ring[(R-1)*R]>200&&Ring[R-1]>200);
    assert(Corner(0).empty()&&Render(Icon::Door,0).empty());
    // With a file name, the icons are written side by side as a picture to look at.
    if(Count>1)
    {
        const int Size=64,Across=10,Down=(static_cast<int>(Icon::Count)-2)/Across+1;
        std::vector<uint8_t> Sheet(static_cast<size_t>(Size)*Across*Size*Down,0);
        for(int I=1;I<static_cast<int>(Icon::Count);++I)
        {
            const auto Mask=Render(static_cast<Icon>(I),Size);
            for(int Y=0;Y<Size;++Y)
                for(int X=0;X<Size;++X)
                    Sheet[(((I-1)/Across)*Size+Y)*static_cast<size_t>(Size*Across)+((I-1)%Across)*Size+X]=Mask[Y*Size+X];
        }
        std::FILE* File=std::fopen(Arguments[1],"wb");
        std::fprintf(File,"P5\n%d %d\n255\n",Size*Across,Size*Down);
        std::fwrite(Sheet.data(),1,Sheet.size(),File);
        std::fclose(File);
    }
    std::puts("ui raster ok");
}
