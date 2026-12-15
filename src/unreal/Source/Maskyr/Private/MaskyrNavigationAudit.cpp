#include "MaskyrNavigationAudit.h"
#include "MaskyrArtStudy.h"
#include "NavigationSystem.h"
#include "NavigationPath.h"
#include "NavMesh/RecastNavMesh.h"
#include "Engine/World.h"

namespace
{
    // Conservative 40cm horizontal capsule clearance. Exact slab intersection.
    bool Intersects(const FVector& A,const FVector& B,const FMaskyrStudyObstacle& Box)
    {
        const FVector Delta=B-A;
        const FVector Half=Box.Size*.5+FVector(40,40,0);
        double Lo=0,Hi=1;
        for(int32 Axis=0;Axis<2;++Axis)
        {
            const double Min=Box.Center[Axis]-Half[Axis],Max=Box.Center[Axis]+Half[Axis];
            if(FMath::Abs(Delta[Axis])<1e-8)
            {
                if(A[Axis]<Min||A[Axis]>Max)return false;
                continue;
            }
            double Enter=(Min-A[Axis])/Delta[Axis],Exit=(Max-A[Axis])/Delta[Axis];
            if(Enter>Exit)Swap(Enter,Exit);
            Lo=FMath::Max(Lo,Enter);Hi=FMath::Min(Hi,Exit);
            if(Lo>Hi)return false;
        }
        return true;
    }
}
bool FMaskyrNavigationAudit::ClearSegment(const FVector& A,const FVector& B)
{
    if(A.ContainsNaN()||B.ContainsNaN()||FMath::Abs(A.X)>1160||FMath::Abs(B.X)>1160||
       FMath::Abs(A.Y)>960||FMath::Abs(B.Y)>960)return false;
    for(const auto& Box:FMaskyrArtStudy::Obstacles())
        if(Intersects(A,B,Box))return false;
    return true;
}
bool FMaskyrNavigationAudit::Audit(UWorld& World,int32& Routes)
{
    check(IsInGameThread());
    Routes=0;
    auto* Nav=UNavigationSystemV1::GetCurrent(&World);
    if(!Nav||!Cast<ARecastNavMesh>(Nav->GetDefaultNavDataInstance(FNavigationSystem::DontCreate)))return false;
    const FVector Pairs[][2]={
        {{-300,0,20},{300,0,20}},{{0,-300,20},{0,300,20}},
        {{0,500,20},{500,0,20}},{{500,0,20},{0,-500,20}},
        {{0,-500,20},{-500,0,20}},{{-500,0,20},{0,500,20}}};
    for(const auto& Pair:Pairs)
    {
        FNavLocation A,B;
        const FVector Extent(20,20,150);
        if(!Nav->ProjectPointToNavigation(Pair[0],A,Extent)||!Nav->ProjectPointToNavigation(Pair[1],B,Extent)||
           FVector::Dist2D(A.Location,Pair[0])>10||FVector::Dist2D(B.Location,Pair[1])>10)return false;
        auto* Path=UNavigationSystemV1::FindPathToLocationSynchronously(&World,A.Location,B.Location);
        if(!IsValid(Path)||!Path->IsValid()||Path->IsPartial()||Path->PathPoints.Num()<2||
           FVector::Dist2D(Path->PathPoints[0],A.Location)>15||FVector::Dist2D(Path->PathPoints.Last(),B.Location)>15)return false;
        for(int32 I=1;I<Path->PathPoints.Num();++I)
            if(!ClearSegment(Path->PathPoints[I-1],Path->PathPoints[I]))return false;
        ++Routes;
    }
    return true;
}
