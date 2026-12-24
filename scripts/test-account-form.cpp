#include "MaskyrAccountForm.h"
#include <cassert>
#include <cstdio>
#include <string>

using MaskyrAccountForm::Problem;

static Problem Check(bool bRegister,const std::string& Name,const std::string& Password,const std::string& Again="")
{
    return MaskyrAccountForm::Check(bRegister,Name.c_str(),static_cast<int>(Name.size()),
        Password.c_str(),static_cast<int>(Password.size()),Again.c_str(),static_cast<int>(Again.size()));
}

int main()
{
    // Signing in only asks for both fields within their bounds; the server decides the rest.
    assert(Check(false,"user1","user1")==Problem::None);
    assert(Check(false,"","user1")==Problem::Name);
    assert(Check(false,"user1","")==Problem::Password);
    assert(Check(false,std::string(21,'a'),"x")==Problem::Name);
    assert(Check(false,"user1",std::string(65,'a'))==Problem::Password);

    // A new account follows the server rules, so the player is told before sending.
    assert(Check(true,"Ezio_1.a-b","una parola lunga","una parola lunga")==Problem::None);
    assert(Check(true,"ab","12345678","12345678")==Problem::Name);
    assert(Check(true,"due parole","12345678","12345678")==Problem::Name);
    assert(Check(true,"perch\xc3\xa8","12345678","12345678")==Problem::Name);
    assert(Check(true,"ezio","1234567","1234567")==Problem::Password);
    assert(Check(true,"ezio","1234567\t9","1234567\t9")==Problem::Password);
    assert(Check(true,"ezio",std::string(64,'a'),std::string(64,'a'))==Problem::None);
    assert(Check(true,"ezio","12345678","12345679")==Problem::Mismatch);
    assert(Check(true,"ezio","12345678","")==Problem::Mismatch);
    // The server is reached by an address written in full, and a room by its six-character code.
    const auto Server=[](const std::string& Text){return MaskyrAccountForm::ServerAddress(Text.c_str(),static_cast<int>(Text.size()));};
    assert(Server("127.0.0.1")&&Server("192.168.1.20")&&Server("10.0.0.255"));
    for(const char* Bad:{"","localhost","10.1","1.2.3","1.2.3.4.5","1.2.3.256","1.2.3.","..1.2.3","1.2.3.4:80","http://1.2.3.4","1111.2.3.4"," 127.0.0.1"})
        assert(!Server(Bad));
    const auto Room=[](const std::string& Text){return MaskyrAccountForm::RoomCode(Text.c_str(),static_cast<int>(Text.size()));};
    assert(Room("ABC234")&&Room("abc234")&&Room("ZZZZZZ"));
    for(const char* Bad:{"","ABC23","ABC2345","ABC 23","ABC/23","ABCDE0","ABCDE1","ABCDEI","ABCDEL","ABCDEO"})
        assert(!Room(Bad));
    std::puts("account-form ok");
    return 0;
}
