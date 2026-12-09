// The room behind the glass, from the Quest 3 room camera (2026-12-06).
//
// RoomCamera (or the preview tool, from its backdrop photo) blurs the camera
// picture into _RoomTex and sets _RoomMatrix, which takes a world point to
// that picture's uv. The matrix is built from where the camera was WHEN IT
// TOOK the picture, so a still room stays still in the glass when the head
// turns: the picture is pinned to the room, not to the head.
//
// The glass then shows the room that is behind each of its pixels: the eye
// ray through the pixel, carried _RoomDepth metres past the glass. The real
// depth is unknown (no depth sensor use, on purpose); the blur hides the
// small error that leaves.
//
// Plain HLSL with legacy samplers, so both the URP glass shader and the
// TextMeshPro-based digit shader (CG) can include it.
#ifndef PIANOGLASS_ROOM_GLASS
#define PIANOGLASS_ROOM_GLASS

sampler2D _RoomTex;      // the blurred room picture
float4x4 _RoomMatrix;    // world point -> (u*w, v*w, 0, w)
float _RoomOn;           // 0 until a picture has arrived (and always off without the camera)
float4 _RoomGain;        // rgb: matches the camera's picture to the system's passthrough
float _RoomDepth;        // metres past the glass where the room is taken to be
float _RoomLod;          // extra blur from the picture's mip chain

// The uv of the room seen through worldPos, moved by bendWS (metres, at the
// room). fade falls to 0 near the edge of the camera's picture and behind it,
// so the glass slides back to its plain look there instead of smearing.
float2 RoomUV(float3 worldPos, float3 bendWS, out float fade)
{
    float3 ray = normalize(worldPos - _WorldSpaceCameraPos.xyz);
    float3 p = worldPos + ray * _RoomDepth + bendWS;
    float4 c = mul(_RoomMatrix, float4(p, 1.0));
    float2 uv = c.xy / max(c.w, 1e-4);
    float2 edge = min(uv, 1.0 - uv);
    fade = c.w > 0.0 ? saturate(min(edge.x, edge.y) / 0.06) : 0.0;
    fade *= _RoomOn;
    return uv;
}

float3 RoomColour(float2 uv)
{
    return tex2Dlod(_RoomTex, float4(uv, 0.0, _RoomLod)).rgb * _RoomGain.rgb;
}

float RoomLuma(float3 c)
{
    return dot(c, float3(0.2126, 0.7152, 0.0722));
}

#endif
