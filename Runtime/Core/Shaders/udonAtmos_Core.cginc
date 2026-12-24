#ifndef UDON_ATMOS_CORE_INCLUDED
#define UDON_ATMOS_CORE_INCLUDED

// === Time ===
// x: timeOfDay (0~1), y: Time.time, z: dayFactor (0~1), w: phaseIndex (0~3)
float4 _UdonAtmo_Time;
// xyz: sunDir (normalized), w: sun visibility weight
float4 _UdonAtmo_SunDir;
// xyz: moonDir (normalized), w: moon visibility weight
float4 _UdonAtmo_MoonDir;

// === Wind ===
// xyz: windDir (normalized), w: windSpeed
float4 _UdonAtmo_WindDir;
// x: gustStrength, y: gustFrequency, z: enabled, w: windTime
float4 _UdonAtmo_WindParams;

// === Weather ===
// x: rain, y: snow, z: clouds, w: thunder
float4 _UdonAtmo_WeatherState;
// x: wetness, y: puddle, z: snowCover, w: reserved
float4 _UdonAtmo_SurfaceState;

#endif