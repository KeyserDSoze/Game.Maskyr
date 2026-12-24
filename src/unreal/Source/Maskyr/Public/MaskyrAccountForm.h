#pragma once

// Rules of the start screen form, without engine types so they can be tested on their own.
namespace MaskyrAccountForm
{
    constexpr int MinimumName=3,MaximumName=20,MinimumPassword=8,MaximumPassword=64;
    enum class Problem {None,Name,Password,Mismatch,Server};

    // An IPv4 address written in full: the server answers to nothing else.
    template<class Char> bool ServerAddress(const Char* Text,int Length)
    {
        if(Length<7||Length>15)return false;
        int Parts=0,Value=0,Digits=0;
        for(int I=0;I<=Length;++I)
        {
            if(I==Length||Text[I]=='.')
            {
                if(Digits==0||Value>255)return false;
                ++Parts;Value=0;Digits=0;
            }
            else if(Text[I]>='0'&&Text[I]<='9'&&Digits<3){Value=Value*10+(Text[I]-'0');++Digits;}
            else return false;
        }
        return Parts==4;
    }

    // The six characters of an invite code; look-alikes (0 O 1 I L) are never used.
    template<class Char> bool RoomCode(const Char* Text,int Length)
    {
        if(Length!=6)return false;
        for(int I=0;I<Length;++I)
        {
            const Char C=Text[I]>='a'&&Text[I]<='z'?static_cast<Char>(Text[I]-'a'+'A'):Text[I];
            if(!((C>='2'&&C<='9')||(C>='A'&&C<='Z'&&C!='I'&&C!='L'&&C!='O')))return false;
        }
        return true;
    }

    template<class Char> bool NameCharacter(Char C)
    {
        return (C>='a'&&C<='z')||(C>='A'&&C<='Z')||(C>='0'&&C<='9')||C=='_'||C=='.'||C=='-';
    }

    // Signing in only bounds the two fields. A new account follows the server rules.
    template<class Char> Problem Check(bool bRegister,const Char* Name,int NameLength,
        const Char* Password,int PasswordLength,const Char* Again,int AgainLength)
    {
        if(NameLength<(bRegister?MinimumName:1)||NameLength>MaximumName)return Problem::Name;
        if(PasswordLength<(bRegister?MinimumPassword:1)||PasswordLength>MaximumPassword)return Problem::Password;
        if(!bRegister)return Problem::None;
        for(int I=0;I<NameLength;++I)if(!NameCharacter(Name[I]))return Problem::Name;
        for(int I=0;I<PasswordLength;++I)
            if(static_cast<unsigned>(Password[I])<32u||static_cast<unsigned>(Password[I])==127u)return Problem::Password;
        if(AgainLength!=PasswordLength)return Problem::Mismatch;
        for(int I=0;I<PasswordLength;++I)if(Password[I]!=Again[I])return Problem::Mismatch;
        return Problem::None;
    }
}
