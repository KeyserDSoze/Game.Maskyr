#pragma once
#include "CoreMinimal.h"

// Local presentation only. Protocol axes remain in world coordinates.
struct FMaskyrViewControls
{
    double Yaw=45.0,Distance=920.0;
    bool bMenu=false,bDiagnostics=false;
    void Adjust(double Orbit,double Zoom,double Seconds);
    FVector2D Axes(double Forward,double Right,bool bFocused) const;
    FVector Camera(const FVector& Focus) const;
};
