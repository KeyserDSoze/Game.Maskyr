#pragma once
#include <stdint.h>

// No C++/UE types, pointers to engine objects or memory ownership cross the ABI.
// Protocol X/Z metres map to UE X/Y centimetres, UE Z up. All calls on game thread.
#if defined(_WIN32)
#define MASKYR_EXPORT extern "C" __declspec(dllexport)
#else
#define MASKYR_EXPORT extern "C" __attribute__((visibility("default")))
#endif
MASKYR_EXPORT int32_t Maskyr_ABI();
MASKYR_EXPORT int32_t Maskyr_Begin();
MASKYR_EXPORT int32_t Maskyr_End();
MASKYR_EXPORT int32_t Maskyr_AddBox(float x,float z,float width,float depth,float height);
MASKYR_EXPORT int32_t Maskyr_StaticClear(float x,float z,float tx,float tz);
MASKYR_EXPORT int32_t Maskyr_Register(int32_t id,float x,float z);
MASKYR_EXPORT int32_t Maskyr_Move(int32_t id,float x,float z,float dx,float dz,float* ax,float* az);
MASKYR_EXPORT int32_t Maskyr_Place(int32_t id,float x,float z);
MASKYR_EXPORT int32_t Maskyr_Visible(int32_t id,int32_t visible);
MASKYR_EXPORT int32_t Maskyr_Line(int32_t actor,int32_t victim,float x,float z,float tx,float tz);

 // Independent spatial ABI v1. Foot heights in metres; line endpoints are literal 3D points.
MASKYR_EXPORT int32_t Maskyr_SpatialABI();
MASKYR_EXPORT int32_t Maskyr_SpatialBegin();
MASKYR_EXPORT int32_t Maskyr_SpatialAddBox(float x,float z,float h,float w,float d,float height);
MASKYR_EXPORT int32_t Maskyr_SpatialRegister(int32_t id,float x,float z,float h);
MASKYR_EXPORT int32_t Maskyr_SpatialPlace(int32_t id,float x,float z,float h);
MASKYR_EXPORT int32_t Maskyr_SpatialSupport(int32_t id,float x,float z,float h);
MASKYR_EXPORT int32_t Maskyr_SpatialSweep(int32_t id,float x,float z,float h,float tx,float tz,float th);
MASKYR_EXPORT int32_t Maskyr_SpatialLine(int32_t id,int32_t victim,float x,float z,float h,float tx,float tz,float th);
MASKYR_EXPORT int32_t Maskyr_SpatialVisible(int32_t id,int32_t visible);
