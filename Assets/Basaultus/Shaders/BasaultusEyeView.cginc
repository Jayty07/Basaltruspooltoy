// Shared by "Printed Eye View" (the warped view) and "Printed Eye Head" (your head drawn from the printed eyes), so both use
// exactly the same eye: position = the printed eye on that side of the visible head (measured on the model, given as an
// offset from this object's origin along its axes: the object sits on the visible head bone and turns with it);
// orientation = your view, or (Follow Head) the way the visible head faces.
#ifndef BASAULTUS_EYE_VIEW_INCLUDED
#define BASAULTUS_EYE_VIEW_INCLUDED

float _HalfSpread;       // (legacy) metres from the middle to each printed eye
float4 _EyeLeft, _EyeRight;   // printed eyes: offsets (metres) from the object's origin along its right / up / forward axes
float _EyeOutward;            // degrees each eye is turned outward (the printed eyes sit on the round sides of the snout)
float _FollowHead, _Strength, _DesktopPreview;
uniform float _VRChatMirrorMode;
uniform float _VRChatCameraMode;

// true when the effect applies to this camera / eye (the wearer's own eyes, not mirrors or VRChat cameras)
bool BasEyeActive()
{
    if (_VRChatMirrorMode > 0.5 || _VRChatCameraMode > 0.5) return false;
#if defined(USING_STEREO_MATRICES)
    return true;
#else
    return _DesktopPreview > 0.5;
#endif
}

// the printed eye for the eye being rendered: world position and axes (right, up, forward), plus the real camera's axes
void BasEyeFrame(out float3 eye, out float3 R, out float3 U, out float3 F, out float3 camR, out float3 camU, out float3 camF)
{
    float side; float3 eyeCenter;
#if defined(USING_STEREO_MATRICES)
    side = unity_StereoEyeIndex == 0 ? -1.0 : 1.0;
    eyeCenter = 0.5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
#else
    side = _DesktopPreview < 1.5 ? -1.0 : 1.0;
    eyeCenter = _WorldSpaceCameraPos;
#endif
    camR = normalize(UNITY_MATRIX_V[0].xyz); camU = normalize(UNITY_MATRIX_V[1].xyz); camF = -normalize(UNITY_MATRIX_V[2].xyz);
    float3 objR = normalize(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
    float3 objU = normalize(mul((float3x3)unity_ObjectToWorld, float3(0, 1, 0)));
    float3 objF = normalize(mul((float3x3)unity_ObjectToWorld, float3(0, 0, 1)));
    float f = saturate(_FollowHead * _Strength);
    R = normalize(lerp(camR, objR, f)); U = normalize(lerp(camU, objU, f)); F = normalize(lerp(camF, objF, f));
    // turn outward round the up axis: the left eye to the left, the right eye to the right
    float a = radians(_EyeOutward) * _Strength, ca = cos(a), sa = sin(a) * side;
    float3 F2 = normalize(F * ca + R * sa), R2 = normalize(R * ca - F * sa);
    F = F2; R = R2;
    float3 org = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
    float3 off = side < 0 ? _EyeLeft.xyz : _EyeRight.xyz;
    float3 printed = org + objR * off.x + objU * off.y + objF * off.z;
    if (dot(off, off) < 1e-8) printed = eyeCenter + R * (side * _HalfSpread);      // not set up yet: the old estimate
    eye = lerp(_WorldSpaceCameraPos, printed, _Strength);
}

#endif
