// Portable checks for the appearance indexes the client accepts, matching VerticalAvatarCatalog.
#include "MaskyrLooks.h"
#include <cassert>
int main()
{
    using namespace MaskyrLooks;
    const int Catalogs[]={4,8};
    for(int Catalog:Catalogs)
    {
        for(int Look=0;Look<Catalog;++Look)assert(Allowed(Look,Catalog)&&!IsRole(Look)&&Borrow(Look,Catalog)==Look);
        // Townsfolk with a fixed role wear looks no player can choose.
        for(int Look=8;Look<=12;++Look)
        {
            assert(Allowed(Look,Catalog)&&IsRole(Look));
            assert(Borrow(Look,Catalog)>=0&&Borrow(Look,Catalog)<Catalog);
        }
        assert(!Allowed(-1,Catalog)&&!Allowed(13,Catalog)&&!IsRole(13));
    }
    assert(!Allowed(4,4)&&!Allowed(7,4));
    // Keeper, shopwoman, lord, guard and preacher borrow a fitting player look.
    assert(Borrow(8,8)==4&&Borrow(9,8)==5&&Borrow(10,8)==0&&Borrow(11,8)==2&&Borrow(12,8)==3);
}
