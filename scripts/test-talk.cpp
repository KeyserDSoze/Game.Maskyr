#include "MaskyrTalk.h"
#include <cassert>
#include <cstring>
#include <set>
#include <string>

int main()
{
    using namespace MaskyrTalk;
    static_assert(Count>=12,"Enough subjects not to repeat soon");
    static_assert(SaidTicks<LineTicks&&AskSeconds<AnswerSeconds,"A pause between lines");
    std::set<std::string> Said,Keys;
    for(const Topic& Each:Topics)
    {
        assert(Keys.insert(Each.Key).second);
        // A key names the voice files, so nothing but letters.
        for(const char* C=Each.Key;*C;++C)assert(*C>='a'&&*C<='z');
        for(const Text& Line:Each.Lines){assert(*Line.English&&*Line.Italian);assert(Said.insert(Line.Italian).second);}
        for(const Text* Line:{&Each.Question,&Each.Answer,&Each.Remark,&Each.Reply})
        {
            assert(*Line->English&&*Line->Italian);
            assert(std::strlen(Line->Italian)<=72&&std::strlen(Line->English)<=72);
        }
    }
    // One seat goes through every line in order, pauses, and moves to another subject.
    const std::uint32_t Piece=Seed(-123,456,42);
    int Heard=0,Last=-1,Changes=0,Topic=TopicAt(Piece,0,0);
    std::set<int> Subjects;
    for(int Tick=0;Tick<TopicTicks*Count;++Tick)
    {
        const int Line=LineAt(Piece,Tick);
        assert(Line>=-1&&Line<Spoken);
        if(Line>=0&&Line!=Last){if(Last>=0)assert(Line==(Last+1)%Spoken);Last=Line;++Heard;}
        if(TopicAt(Piece,Tick,0)!=Topic){Topic=TopicAt(Piece,Tick,0);++Changes;assert(LineAt(Piece,Tick)==0);}
        Subjects.insert(TopicAt(Piece,Tick,0));
    }
    assert(Heard>=Spoken*(Count-1)&&Changes>=Count-1&&static_cast<int>(Subjects.size())==Count);
    assert(TopicAt(Piece,500,1)==(TopicAt(Piece,500,0)+1)%Count);
    assert(LineAt(Piece,-5)==LineAt(Piece,0));
    // Two seats are not in step.
    assert(Seed(10,20,0)!=Seed(20,10,0));
    // In front of a seat, not behind or beside it, and close.
    assert(Before(0,1.2,0,1)&&Before(.6,.9,0,1));
    assert(!Before(0,-1.2,0,1)&&!Before(1.5,.1,0,1)&&!Before(0,3,0,1));
}
