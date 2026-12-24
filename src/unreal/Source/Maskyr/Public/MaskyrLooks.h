#pragma once

// Appearance indexes: players choose among the first four or eight looks; 8 to 12 are worn
// only by townsfolk with a fixed role (keeper, shopwoman, lord, guard, preacher).
namespace MaskyrLooks
{
    constexpr int FirstRole=8,Roles=5;
    constexpr bool IsRole(int Look){return Look>=FirstRole&&Look<FirstRole+Roles;}
    // Whether a body may wear this look in a match with this many player looks.
    constexpr bool Allowed(int Look,int Catalog){return (Look>=0&&Look<Catalog)||IsRole(Look);}
    // The player look a role borrows where its own art is missing.
    constexpr int Borrow(int Look,int Catalog)
    {
        constexpr int Borrowed[Roles]={4,5,0,2,3};
        return IsRole(Look)?Borrowed[Look-FirstRole]%Catalog:Look;
    }
}
