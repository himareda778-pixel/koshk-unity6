#!/usr/bin/env python3
"""Write Assets/Scenes/Kiosk.unity from the editor's own URP template scene.

A scene file is YAML full of GUIDs; a hand-invented one is exactly what stops a project opening.
So the settings blocks and the camera/light component blocks are taken verbatim from the template
that ships with the editor, and only the numbers and the kiosk object are written here.

usage: python3 Tools/Package/make_scene.py [template.unity]
"""
import math, re, sys, pathlib

TEMPLATE = sys.argv[1] if len(sys.argv) > 1 else \
    "/tmp/tmpl/package/ProjectData~/Assets/Scenes/SampleScene.unity"
OUT = pathlib.Path("Assets/Scenes/Kiosk.unity")

def quat_from_forward(fx, fy, fz):
    """Quaternion.LookRotation(forward, up=+Y)."""
    n = math.sqrt(fx*fx + fy*fy + fz*fz)
    zx, zy, zz = fx/n, fy/n, fz/n
    # x = normalize(cross(up, z)) with up = (0,1,0)
    xx, xy, xz = (1*zz - 0*zy), (0*zx - 0*zz), (0*zy - 1*zx)
    nx = math.sqrt(xx*xx + xy*xy + xz*xz)
    if nx < 1e-6:                      # looking straight up or down
        xx, xy, xz = 1.0, 0.0, 0.0
    else:
        xx, xy, xz = xx/nx, xy/nx, xz/nx
    # y = cross(z, x)
    yx, yy, yz = (zy*xz - zz*xy), (zz*xx - zx*xz), (zx*xy - zy*xx)
    m00, m01, m02 = xx, yx, zx
    m10, m11, m12 = xy, yy, zy
    m20, m21, m22 = xz, yz, zz
    tr = m00 + m11 + m22
    if tr > 0:
        s = math.sqrt(tr + 1.0) * 2
        w = 0.25 * s; x = (m21 - m12) / s; y = (m02 - m20) / s; z = (m10 - m01) / s
    elif m00 > m11 and m00 > m22:
        s = math.sqrt(1.0 + m00 - m11 - m22) * 2
        w = (m21 - m12) / s; x = 0.25 * s; y = (m01 + m10) / s; z = (m02 + m20) / s
    elif m11 > m22:
        s = math.sqrt(1.0 + m11 - m00 - m22) * 2
        w = (m02 - m20) / s; x = (m01 + m10) / s; y = 0.25 * s; z = (m12 + m21) / s
    else:
        s = math.sqrt(1.0 + m22 - m00 - m11) * 2
        w = (m10 - m01) / s; x = (m02 + m20) / s; y = (m12 + m21) / s; z = 0.25 * s
    return x, y, z, w

def euler(x, y, z, w):
    """ZYX euler hint for the inspector, degrees."""
    sinp = 2*(w*y - z*x); sinp = max(-1.0, min(1.0, sinp))
    pitch = math.degrees(math.asin(sinp))
    yaw = math.degrees(math.atan2(2*(w*y + z*x), 1 - 2*(y*y + x*x)))
    roll = math.degrees(math.atan2(2*(w*z + x*y), 1 - 2*(z*z + x*x)))
    return pitch, yaw, roll

def fmt(q):
    return "{x: %.6f, y: %.6f, z: %.6f, w: %.6f}" % q

CAM_POS = (-0.30, 1.80, 0.26)
CAM_TARGET = (-0.55, 0.62, -2.10)
SUN_DIR = (-0.42, -0.72, 0.55)

cam_fwd = tuple(CAM_TARGET[i] - CAM_POS[i] for i in range(3))
cam_q = quat_from_forward(*cam_fwd)
cam_e = euler(*cam_q)
sun_q = quat_from_forward(*SUN_DIR)
sun_e = euler(*sun_q)

src = pathlib.Path(TEMPLATE).read_text()

# keep the four settings blocks, drop everything the template put in the scene
head = src.split("--- !u!1 &")[0].rstrip()
head = head[:head.rindex("\n--- !u!")] if "\n--- !u!" in head else head
head = head.rstrip() + "\n"      # the last document must end its line, or the next one glues on

def guid(path):
    m = re.search(r"guid:\s*([0-9a-f]{32})", pathlib.Path(path).read_text())
    return m.group(1)

RUNTIME = guid("Assets/Scripts/Runtime/KioskRuntime.cs.meta")
HUD = guid("Assets/Scripts/Runtime/KioskHud.cs.meta")
QUALITY = guid("Assets/Scripts/Runtime/KioskQualityControl.cs.meta")
POINTER = guid("Assets/Scripts/Runtime/KioskPointerSurface.cs.meta")

CAM_GO, CAM_T, CAM_C, CAM_A, CAM_D = 330585543, 330585546, 330585545, 330585544, 330585547
LIGHT_GO, LIGHT_T, LIGHT_L, LIGHT_D = 410087039, 410087041, 410087040, 410087042
K_GO, K_T, K_RT, K_HUD, K_Q, K_P = 900100, 900101, 900102, 900103, 900104, 900105

body = f"""--- !u!1 &{CAM_GO}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {CAM_T}}}
  - component: {{fileID: {CAM_C}}}
  - component: {{fileID: {CAM_A}}}
  - component: {{fileID: {CAM_D}}}
  m_Layer: 0
  m_Name: Main Camera
  m_TagString: MainCamera
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!81 &{CAM_A}
AudioListener:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {CAM_GO}}}
  m_Enabled: 1
--- !u!20 &{CAM_C}
Camera:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {CAM_GO}}}
  m_Enabled: 1
  serializedVersion: 2
  m_ClearFlags: 1
  m_BackGroundColor: {{r: 0.19215687, g: 0.3019608, b: 0.4745098, a: 0}}
  m_projectionMatrixMode: 1
  m_GateFitMode: 2
  m_FOVAxisMode: 0
  m_SensorSize: {{x: 36, y: 24}}
  m_LensShift: {{x: 0, y: 0}}
  m_FocalLength: 50
  m_NormalizedViewPortRect:
    serializedVersion: 2
    x: 0
    y: 0
    width: 1
    height: 1
  near clip plane: 0.03
  far clip plane: 150
  field of view: 68
  orthographic: 0
  orthographic size: 5
  m_Depth: -1
  m_CullingMask:
    serializedVersion: 2
    m_Bits: 4294967295
  m_RenderingPath: -1
  m_TargetTexture: {{fileID: 0}}
  m_TargetDisplay: 0
  m_TargetEye: 3
  m_HDR: 1
  m_AllowMSAA: 1
  m_AllowDynamicResolution: 0
  m_ForceIntoRT: 0
  m_OcclusionCulling: 1
  m_StereoConvergence: 10
  m_StereoSeparation: 0.022
--- !u!4 &{CAM_T}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {CAM_GO}}}
  serializedVersion: 2
  m_LocalRotation: {fmt(cam_q)}
  m_LocalPosition: {{x: {CAM_POS[0]}, y: {CAM_POS[1]}, z: {CAM_POS[2]}}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: 0}}
  m_LocalEulerAnglesHint: {{x: {cam_e[0]:.4f}, y: {cam_e[1]:.4f}, z: {cam_e[2]:.4f}}}
--- !u!114 &{CAM_D}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {CAM_GO}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: a79441f348de89743a2939f4d699eac1, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_RenderShadows: 1
  m_RequiresDepthTextureOption: 2
  m_RequiresOpaqueTextureOption: 2
  m_CameraType: 0
  m_Cameras: []
  m_RendererIndex: -1
  m_VolumeLayerMask:
    serializedVersion: 2
    m_Bits: 1
  m_VolumeTrigger: {{fileID: 0}}
  m_VolumeFrameworkUpdateModeOption: 2
  m_RenderPostProcessing: 0
  m_Antialiasing: 0
  m_AntialiasingQuality: 2
  m_StopNaN: 0
  m_Dithering: 0
  m_ClearDepth: 1
  m_AllowXRRendering: 1
  m_AllowHDROutput: 1
  m_UseScreenCoordOverride: 0
  m_ScreenSizeOverride: {{x: 0, y: 0, z: 0, w: 0}}
  m_ScreenCoordScaleBias: {{x: 0, y: 0, z: 0, w: 0}}
  m_RequiresDepthTexture: 0
  m_RequiresColorTexture: 0
  m_Version: 2
  m_TaaSettings:
    m_Quality: 3
    m_FrameInfluence: 0.1
    m_JitterScale: 1
    m_MipBias: 0
    m_VarianceClampScale: 0.9
    m_ContrastAdaptiveSharpening: 0
--- !u!1 &{LIGHT_GO}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {LIGHT_T}}}
  - component: {{fileID: {LIGHT_L}}}
  - component: {{fileID: {LIGHT_D}}}
  m_Layer: 0
  m_Name: Sun
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!108 &{LIGHT_L}
Light:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {LIGHT_GO}}}
  m_Enabled: 1
  serializedVersion: 11
  m_Type: 1
  m_Color: {{r: 1, g: 0.93, b: 0.80, a: 1}}
  m_Intensity: 3
  m_Range: 10
  m_SpotAngle: 30
  m_InnerSpotAngle: 21.80208
  m_CookieSize: 10
  m_Shadows:
    m_Type: 2
    m_Resolution: -1
    m_CustomResolution: -1
    m_Strength: 1
    m_Bias: 0.05
    m_NormalBias: 0.4
    m_NearPlane: 0.2
    m_UseCullingMatrixOverride: 0
  m_Cookie: {{fileID: 0}}
  m_DrawHalo: 0
  m_Flare: {{fileID: 0}}
  m_RenderMode: 0
  m_CullingMask:
    serializedVersion: 2
    m_Bits: 4294967295
  m_RenderingLayerMask: 1
  m_Lightmapping: 4
  m_LightShadowCasterMode: 0
  m_AreaSize: {{x: 1, y: 1}}
  m_BounceIntensity: 1
  m_ColorTemperature: 5000
  m_UseColorTemperature: 0
  m_BoundingSphereOverride: {{x: 0, y: 0, z: 0, w: 0}}
  m_UseBoundingSphereOverride: 0
  m_UseViewFrustumForShadowCasterCull: 1
  m_ForceVisible: 0
  m_ShadowRadius: 0
  m_ShadowAngle: 0
--- !u!4 &{LIGHT_T}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {LIGHT_GO}}}
  serializedVersion: 2
  m_LocalRotation: {fmt(sun_q)}
  m_LocalPosition: {{x: 0, y: 3, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: 0}}
  m_LocalEulerAnglesHint: {{x: {sun_e[0]:.4f}, y: {sun_e[1]:.4f}, z: {sun_e[2]:.4f}}}
--- !u!114 &{LIGHT_D}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {LIGHT_GO}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: 474bcb49853aa07438625e644c072ee6, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  m_Version: 3
  m_UsePipelineSettings: 1
  m_AdditionalLightsShadowResolutionTier: 2
  m_LightLayerMask: 1
  m_RenderingLayers: 1
  m_CustomShadowLayers: 0
  m_ShadowLayerMask: 1
  m_ShadowRenderingLayers: 1
  m_LightCookieSize: {{x: 1, y: 1}}
  m_LightCookieOffset: {{x: 0, y: 0}}
  m_SoftShadowQuality: 1
--- !u!1 &{K_GO}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {K_T}}}
  - component: {{fileID: {K_RT}}}
  - component: {{fileID: {K_HUD}}}
  - component: {{fileID: {K_Q}}}
  - component: {{fileID: {K_P}}}
  m_Layer: 0
  m_Name: Kiosk
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{K_T}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {K_GO}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {{fileID: 0}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
--- !u!114 &{K_RT}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {K_GO}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {RUNTIME}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  View: {{fileID: {CAM_C}}}
  DayLengthSeconds: 240
--- !u!114 &{K_HUD}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {K_GO}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {HUD}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  Runtime: {{fileID: {K_RT}}}
  DesignWidth: 1280
  DesignHeight: 720
--- !u!114 &{K_Q}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {K_GO}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {QUALITY}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
  ShowPanel: 1
  CycleKey: 283
--- !u!114 &{K_P}
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {K_GO}}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {POINTER}, type: 3}}
  m_Name: 
  m_EditorClassIdentifier: 
--- !u!1660057539 &9223372036854775807
SceneRoots:
  m_ObjectHideFlags: 0
  m_Roots:
  - {{fileID: {CAM_T}}}
  - {{fileID: {LIGHT_T}}}
  - {{fileID: {K_T}}}
"""

OUT.parent.mkdir(parents=True, exist_ok=True)
OUT.write_text(head + body)
print("wrote", OUT, len((head + body).splitlines()), "lines")
