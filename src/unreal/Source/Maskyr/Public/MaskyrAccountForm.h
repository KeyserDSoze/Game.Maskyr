#pragma once

// Rules of the start screen form, without engine types so they can be tested on their own.
namespace MaskyrAccountForm
{
    constexpr int MinimumName=3,MaximumName=20,MinimumPassword=8,MaximumPassword=64;
    enum class Problem {None,Name,Password,Mismatch};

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
