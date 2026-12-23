// The surface of carried gear, shared by TravelGear and by TravelGearInk (the same with the hero's contour).
// Include after ToonLighting.cginc.
float _Revealed, _Grain;

void GearSurf(Input IN, inout SurfaceOutput o)
{
    float3 p = mul(unity_WorldToObject, float4(IN.worldPos,1)).xyz;
    clip(_Revealed - p.z);
    ToonSurf(IN, o);
    float metal = smoothstep(0.3,0.86,IN.color.a);
    float3 v = normalize(_WorldSpaceCameraPos - IN.worldPos);
    float3 n = normalize(IN.worldNormal);
    float3 r = reflect(-v,n);
    float polish = smoothstep(0.64,0.75,abs(dot(r, float3(0.25,0.89,0.38))));
    float skyLine = 1.0 - smoothstep(0.035,0.18,abs(r.y-0.43));
    float fade = 1.0 - smoothstep(1.5,4.5,distance(_WorldSpaceCameraPos,IN.worldPos));
    float grain = ZxNoise(float2(p.x+p.y*0.67,p.z*0.25)*180.0);
    float stipple = ZxNoise(float2(p.x-p.z,p.y+p.z)*390.0);
    o.Albedo *= 1.0 + _Grain * fade * (lerp(grain,stipple,0.26)-0.5) * lerp(0.34,0.09,metal);
    o.Albedo *= lerp(1.0,0.68 + 0.36 * saturate(r.y+0.36) + polish * 0.19,metal);
    o.Specular += metal * 0.31;
    o.Emission = metal * (0.05 * polish + skyLine * 0.19) * ZxAmbientFor(n) * float3(0.82,0.92,1.0);
}
