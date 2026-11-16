// Shared by "Printed Eye View" (the warped view) and "Printed Eye Head" (your head drawn from the printed eyes), so both use
// exactly the same eye: position = halfway between your real eyes, moved out sideways to the printed eye on that side;
// orientation = your view, or (Follow Head) the way the visible head faces. The object this runs on must turn with the
// visible head (the setup constrains it to the head), so its axes are the head's axes.
#ifndef BASAULTUS_EYE_VIEW_INCLUDED
#define BASAULTUS_EYE_VIEW_INCLUDED

float _HalfSpread;       // metres from the middle to each printed eye (set by the setup for the avatar's size)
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
    eye = lerp(_WorldSpaceCameraPos, eyeCenter + R * (side * _HalfSpread), _Strength);
}

#endif
