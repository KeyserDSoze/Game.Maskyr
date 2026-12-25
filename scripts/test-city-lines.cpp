#include "MaskyrCityLines.h"
#include <cassert>
#include <cstring>

int main()
{
    using namespace MaskyrCity;
    int Spoke=0,Kinds=0;
    for(const Scene& Each:Scenes)
    {
        ++Kinds;
        assert(Find(Each.Kind)==&Each);
        assert(*Each.Notice.English&&*Each.Notice.Italian);
        if(LineCount(Each)==0)continue;
        ++Spoke;
        assert(*Each.Speaker.English&&*Each.Speaker.Italian);
        for(int I=0;I<Spoken;++I)
        {
            assert(Each.Lines[I].English&&*Each.Lines[I].English);
            assert(Each.Lines[I].Italian&&*Each.Lines[I].Italian);
            for(int J=0;J<I;++J)assert(std::strcmp(Each.Lines[I].Italian,Each.Lines[J].Italian)!=0);
        }
    }
    // Everything but the evening has something to say.
    assert(Kinds>=20&&Spoke==Kinds-1);
    assert(!Find("riot")&&LineCount(*Find("dusk"))==0);
    static_assert(SaidTicks<LineTicks&&NoticeTicks>=LineTicks,"A pause between lines");
}
