using System.Collections.Generic;

using UnityEngine;
using UnityEngine.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(Renderer))]
public class XWMirror : MonoBehaviour
{
    public enum StereoMode { PerEye, Mono }

    [Header("Mirror surface")]
    public Vector3 localNormal = new(0f, 0f, -1f);
    public float clipPlaneOffset = 0.01f;

    [Header("What the mirror sees")]
    public LayerMask reflectLayers = ~0;
    public float drawDistance = 25f;
    public int rendererIndex = -1;
    public bool clearToSkybox = true;
    public Cubemap skyCubemap;
    public Color clearColor = new(0.35f, 0.45f, 0.55f, 1f);
    [Range(0.1f, 2f)] public float lodBiasMultiplier = 0.5f;

    [Header("Quality")]
    public StereoMode stereoMode = StereoMode.PerEye;
    [Range(0.1f, 1f)] public float resolutionScale = 0.5f;
    public int maxTextureSize = 1024;
    public int minTextureSize = 128;
    public float maxViewDistance = 12f;
    public float fadeDistance = 2f;
    [Range(1, 4)] public int renderEveryNthFrame = 1;

    [Header("Cameras")]
    public Camera targetCamera;
    public bool renderInSceneView = false;

    public static int MaxMirrorsPerFrame = 1;

    static readonly int ID_Tex0 = Shader.PropertyToID("_MirrorTex0");
    static readonly int ID_Tex1 = Shader.PropertyToID("_MirrorTex1");
    static readonly int ID_VP0 = Shader.PropertyToID("_MirrorVP0");
    static readonly int ID_VP1 = Shader.PropertyToID("_MirrorVP1");
    static readonly int ID_Active = Shader.PropertyToID("_MirrorActive");
    static readonly int ID_Normal = Shader.PropertyToID("_MirrorNormal");
    static readonly int ID_SkyMode = Shader.PropertyToID("_SkyMode");
    static readonly int ID_SkyCube = Shader.PropertyToID("_SkyCube");
    static readonly int ID_SkyParams = Shader.PropertyToID("_SkyParams");
    static readonly int ID_SkyTint = Shader.PropertyToID("_SkyTint");
    static readonly int ID_SkyTex = Shader.PropertyToID("_Tex");
    static readonly int ID_SkyRotation = Shader.PropertyToID("_Rotation");
    static readonly int ID_SkyExposure = Shader.PropertyToID("_Exposure");
    static readonly int ID_SkyMatTint = Shader.PropertyToID("_Tint");

    static readonly HashSet<Camera> s_MirrorCameras = new HashSet<Camera>();
    static readonly List<XRDisplaySubsystem> s_Displays = new List<XRDisplaySubsystem>();
    static int s_BudgetFrame = -1;
    static int s_BudgetUsed;

    static readonly Matrix4x4 s_FlipX = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));

    Renderer _renderer;
    MaterialPropertyBlock _mpb;
    readonly Camera[] _eyeCams = new Camera[2];
    readonly RenderTexture[] _eyeRTs = new RenderTexture[2];
    readonly Matrix4x4[] _mirrorVP = { Matrix4x4.identity, Matrix4x4.identity };
    readonly Vector3[] _localCorners = new Vector3[8];
    readonly Vector3[] _worldCorners = new Vector3[8];
    UniversalRenderPipeline.SingleCameraRequest _request;
    float _active = -1f;

    readonly Matrix4x4[] _eyeView = new Matrix4x4[2];
    readonly Matrix4x4[] _eyeProj = new Matrix4x4[2];
    int _eyeCount;
    int _eyePixelW, _eyePixelH;

    void OnEnable()
    {
        _renderer = GetComponent<Renderer>();
        _mpb ??= new MaterialPropertyBlock();
        _request = new UniversalRenderPipeline.SingleCameraRequest();
        CacheLocalCorners();
        _active = -1f;
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        SetActive(0f);
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        for (int i = 0; i < 2; i++)
        {
            if (_eyeRTs[i] != null) { RenderTexture.ReleaseTemporary(_eyeRTs[i]); _eyeRTs[i] = null; }
            if (_eyeCams[i] != null)
            {
                s_MirrorCameras.Remove(_eyeCams[i]);
                if (Application.isPlaying) Destroy(_eyeCams[i].gameObject);
                else DestroyImmediate(_eyeCams[i].gameObject);
                _eyeCams[i] = null;
            }
        }
    }

    void OnValidate()
    {
        maxTextureSize = Mathf.Max(64, maxTextureSize);
        minTextureSize = Mathf.Clamp(minTextureSize, 32, maxTextureSize);
        fadeDistance = Mathf.Max(0.01f, fadeDistance);
    }

    void CacheLocalCorners()
    {
        Bounds b;
        var mf = GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null) b = mf.sharedMesh.bounds;
        else b = new Bounds(Vector3.zero, Vector3.one);
        Vector3 c = b.center, e = b.extents;
        for (int i = 0; i < 8; i++)
            _localCorners[i] = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
    }

    bool ShouldHandle(Camera cam)
    {
        if (s_MirrorCameras.Contains(cam)) return false;
        if (cam.cameraType == CameraType.SceneView) return renderInSceneView;
        if (cam.cameraType != CameraType.Game) return false;
        return targetCamera != null ? cam == targetCamera : cam.CompareTag("MainCamera");
    }

    void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
    {
        if (_renderer == null || !_renderer.enabled || !ShouldHandle(cam)) return;
        bool isGame = cam.cameraType == CameraType.Game;

        if (isGame && renderEveryNthFrame > 1 && (Time.frameCount % renderEveryNthFrame) != 0 && _active > 0f)
            return;

        GatherEyes(cam);
        if (stereoMode == StereoMode.Mono && _eyeCount == 2)
        {
            _eyeView[0] = cam.worldToCameraMatrix;
            _eyeCount = 1;
        }

        Vector3 n = transform.TransformDirection(localNormal).normalized;
        Vector3 p0 = transform.position;
        float d = -Vector3.Dot(n, p0);

        Matrix4x4 l2w = transform.localToWorldMatrix;
        for (int i = 0; i < 8; i++) _worldCorners[i] = l2w.MultiplyPoint3x4(_localCorners[i]);

        Vector3 head = cam.transform.position;
        float side = Vector3.Dot(n, head) + d;
        float dist = Vector3.Distance(head, _renderer.bounds.ClosestPoint(head));
        float fade = Mathf.Clamp01((maxViewDistance - dist) / fadeDistance);
        if (side <= 0f || fade <= 0f) { SetActive(0f); return; }

        if (isGame)
        {
            if (s_BudgetFrame != Time.frameCount) { s_BudgetFrame = Time.frameCount; s_BudgetUsed = 0; }
            if (s_BudgetUsed >= MaxMirrorsPerFrame) { SetActive(0f); return; }
        }

        Matrix4x4 R = ReflectionMatrix(n, d);
        bool anyRendered = false;
        float oldLodBias = QualitySettings.lodBias;
        QualitySettings.lodBias = oldLodBias * lodBiasMultiplier;

        for (int eye = 0; eye < _eyeCount; eye++)
        {
            Matrix4x4 V = _eyeView[eye];
            Matrix4x4 P = _eyeProj[eye];

            if (!ComputeCrop(P * V, out Matrix4x4 C, out float fracW, out float fracH))
                continue;

            if (drawDistance > 0f)
            {
                Vector3 eyeWS = V.inverse.GetColumn(3);
                P = WithFarPlane(P, Vector3.Dot(n, eyeWS) + d + drawDistance);
            }

            Matrix4x4 Vr = V * R;
            Vector4 clipPlane = CameraSpacePlane(Vr, p0, n, clipPlaneOffset);
            Matrix4x4 Pobl = ObliqueProjection(P, clipPlane);
            Matrix4x4 Pfinal = s_FlipX * C * Pobl;

            Camera rc = GetEyeCamera(eye);

            Matrix4x4 camToWorld = V.inverse;
            Vector3 eyePos = camToWorld.GetColumn(3);
            Vector3 fwd = -(Vector3)camToWorld.GetColumn(2);
            Vector3 up = camToWorld.GetColumn(1);
            rc.transform.SetPositionAndRotation(R.MultiplyPoint3x4(eyePos),
                Quaternion.LookRotation(R.MultiplyVector(fwd), R.MultiplyVector(up)));
            rc.worldToCameraMatrix = Vr;
            rc.projectionMatrix = Pfinal;
            rc.cullingMatrix = (C * P) * Vr;
            rc.cullingMask = reflectLayers;
            rc.clearFlags = CameraClearFlags.SolidColor; // never a skybox pass: alpha 0 marks sky for the shader
            rc.backgroundColor = clearToSkybox ? new Color(0f, 0f, 0f, 0f) : new Color(clearColor.r, clearColor.g, clearColor.b, 1f);

            int w = SnapSize(fracW * _eyePixelW * resolutionScale);
            int h = SnapSize(fracH * _eyePixelH * resolutionScale);
            RenderTexture rt = EnsureRT(eye, w, h);

            _request.destination = rt;
            if (!RenderPipeline.SupportsRenderRequest(rc, _request)) continue;
            RenderPipeline.SubmitRenderRequest(rc, _request);

            _mirrorVP[eye] = Pfinal * Vr;
            anyRendered = true;
        }

        QualitySettings.lodBias = oldLodBias;

        if (!anyRendered) { SetActive(0f); return; }
        if (isGame) s_BudgetUsed++;

        if (_eyeCount == 1) { _mirrorVP[1] = _mirrorVP[0]; }
        _renderer.GetPropertyBlock(_mpb);
        _mpb.SetTexture(ID_Tex0, _eyeRTs[0] != null ? _eyeRTs[0] : Texture2D.blackTexture);
        _mpb.SetTexture(ID_Tex1, _eyeCount == 1 || _eyeRTs[1] == null ? _mpb.GetTexture(ID_Tex0) : _eyeRTs[1]);
        _mpb.SetMatrix(ID_VP0, _mirrorVP[0]);
        _mpb.SetMatrix(ID_VP1, _mirrorVP[1]);
        _mpb.SetFloat(ID_Active, fade);
        _mpb.SetVector(ID_Normal, n);
        SetSky(_mpb);
        _renderer.SetPropertyBlock(_mpb);
        _active = fade;
    }

    void GatherEyes(Camera cam)
    {
        _eyeCount = 0;
        if (cam.cameraType == CameraType.Game && XRSettings.enabled)
        {
            SubsystemManager.GetSubsystems(s_Displays);
            for (int di = 0; di < s_Displays.Count && _eyeCount == 0; di++)
            {
                var display = s_Displays[di];
                if (!display.running) continue;
                int passCount = display.GetRenderPassCount();
                for (int pi = 0; pi < passCount && _eyeCount < 2; pi++)
                {
                    display.GetRenderPass(pi, out XRDisplaySubsystem.XRRenderPass pass);
                    int paramCount = pass.GetRenderParameterCount();
                    for (int k = 0; k < paramCount && _eyeCount < 2; k++)
                    {
                        pass.GetRenderParameter(cam, k, out XRDisplaySubsystem.XRRenderParameter rp);
                        _eyeView[_eyeCount] = rp.view;
                        _eyeProj[_eyeCount] = rp.projection;
                        _eyeCount++;
                    }
                }
            }
            if (_eyeCount > 0)
            {
                _eyePixelW = Mathf.Max(1, XRSettings.eyeTextureWidth);
                _eyePixelH = Mathf.Max(1, XRSettings.eyeTextureHeight);
                return;
            }
        }

        _eyeView[0] = cam.worldToCameraMatrix;
        _eyeProj[0] = cam.projectionMatrix;
        _eyeCount = 1;
        _eyePixelW = Mathf.Max(1, cam.pixelWidth);
        _eyePixelH = Mathf.Max(1, cam.pixelHeight);
    }

    bool ComputeCrop(Matrix4x4 viewProj, out Matrix4x4 crop, out float fracW, out float fracH)
    {
        crop = Matrix4x4.identity;
        float minX = 1f, minY = 1f, maxX = -1f, maxY = -1f;
        bool behind = false;
        for (int i = 0; i < 8; i++)
        {
            Vector4 c = viewProj * new Vector4(_worldCorners[i].x, _worldCorners[i].y, _worldCorners[i].z, 1f);
            if (c.w <= 1e-4f) { behind = true; break; }
            float x = c.x / c.w, y = c.y / c.w;
            if (x < minX) minX = x; if (x > maxX) maxX = x;
            if (y < minY) minY = y; if (y > maxY) maxY = y;
        }

        if (behind) { minX = -1f; maxX = 1f; minY = -1f; maxY = 1f; } // head is very close: use full eye
        else
        {
            if (maxX < -1f || minX > 1f || maxY < -1f || minY > 1f) { fracW = fracH = 0f; return false; }
            const float m = 0.02f;
            minX = Mathf.Max(-1f, minX - m); maxX = Mathf.Min(1f, maxX + m);
            minY = Mathf.Max(-1f, minY - m); maxY = Mathf.Min(1f, maxY + m);
        }

        float wN = Mathf.Max(1e-3f, maxX - minX), hN = Mathf.Max(1e-3f, maxY - minY);
        crop.m00 = 2f / wN; crop.m03 = -(maxX + minX) / wN;
        crop.m11 = 2f / hN; crop.m13 = -(maxY + minY) / hN;
        fracW = wN * 0.5f; fracH = hN * 0.5f;
        return true;
    }

    int SnapSize(float px)
    {
        int s = Mathf.CeilToInt(px / 64f) * 64;
        return Mathf.Clamp(s, minTextureSize, maxTextureSize);
    }

    RenderTexture EnsureRT(int eye, int w, int h)
    {
        var rt = _eyeRTs[eye];
        if (rt != null && rt.width == w && rt.height == h) return rt;
        if (rt != null) RenderTexture.ReleaseTemporary(rt);

        var desc = new RenderTextureDescriptor(w, h, RenderTextureFormat.ARGB32, 16)
        {
            msaaSamples = 1,
            useMipMap = false,
            autoGenerateMips = false,
            sRGB = QualitySettings.activeColorSpace == ColorSpace.Linear,
            memoryless = RenderTextureMemoryless.Depth,
        };
        rt = RenderTexture.GetTemporary(desc);
        rt.wrapMode = TextureWrapMode.Clamp;
        rt.filterMode = FilterMode.Bilinear;
        rt.name = "HHMirror_Eye" + eye;
        _eyeRTs[eye] = rt;
        return rt;
    }

    Camera GetEyeCamera(int eye)
    {
        if (_eyeCams[eye] != null) return _eyeCams[eye];
        var go = new GameObject("HHMirrorCam_" + eye) { hideFlags = HideFlags.HideAndDontSave };
        var c = go.AddComponent<Camera>();
        c.enabled = false;
        c.allowHDR = false;
        c.allowMSAA = false;
        c.allowDynamicResolution = false;
        c.useOcclusionCulling = false;

        var data = c.GetUniversalAdditionalCameraData();
        data.renderType = CameraRenderType.Base;
        data.allowXRRendering = false;
        data.renderShadows = false;
        data.requiresColorOption = CameraOverrideOption.Off;
        data.requiresDepthOption = CameraOverrideOption.Off;
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.None;
        data.stopNaN = false;
        data.dithering = false;
        data.volumeLayerMask = 0;
        if (rendererIndex >= 0) data.SetRenderer(rendererIndex);

        _eyeCams[eye] = c;
        s_MirrorCameras.Add(c);
        return c;
    }

    void SetSky(MaterialPropertyBlock mpb)
    {
        if (!clearToSkybox) { mpb.SetFloat(ID_SkyMode, 0f); return; }

        Cubemap cube = skyCubemap;
        float rotation = 0f, exposure = 1f;
        Color tint = Color.white;
        Material sky = RenderSettings.skybox;
        if (cube == null && sky != null && sky.HasProperty(ID_SkyTex))
        {
            cube = sky.GetTexture(ID_SkyTex) as Cubemap;
            if (cube != null)
            {
                if (sky.HasProperty(ID_SkyRotation)) rotation = sky.GetFloat(ID_SkyRotation);
                if (sky.HasProperty(ID_SkyExposure)) exposure = sky.GetFloat(ID_SkyExposure);
                if (sky.HasProperty(ID_SkyMatTint))
                {
                    float dbl = QualitySettings.activeColorSpace == ColorSpace.Linear ? 4.59479380f : 2f;
                    tint = sky.GetColor(ID_SkyMatTint).linear * dbl;
                }
            }
        }

        if (cube != null)
        {
            mpb.SetFloat(ID_SkyMode, 1f);
            mpb.SetTexture(ID_SkyCube, cube);
            mpb.SetVector(ID_SkyParams, new Vector4(-rotation * Mathf.Deg2Rad, exposure, 0f, 0f));
            mpb.SetVector(ID_SkyTint, (Vector4)tint); // already linear; SetColor would convert again
        }
        else mpb.SetFloat(ID_SkyMode, 2f);
    }

    void SetActive(float a)
    {
        if (_renderer == null || _active == a) return;
        _active = a;
        _renderer.GetPropertyBlock(_mpb);
        _mpb.SetFloat(ID_Active, a);
        _renderer.SetPropertyBlock(_mpb);
    }

    static Matrix4x4 ReflectionMatrix(Vector3 n, float d)
    {
        Matrix4x4 m = Matrix4x4.identity;
        m.m00 = 1f - 2f * n.x * n.x; m.m01 = -2f * n.x * n.y;     m.m02 = -2f * n.x * n.z;     m.m03 = -2f * d * n.x;
        m.m10 = -2f * n.y * n.x;     m.m11 = 1f - 2f * n.y * n.y; m.m12 = -2f * n.y * n.z;     m.m13 = -2f * d * n.y;
        m.m20 = -2f * n.z * n.x;     m.m21 = -2f * n.z * n.y;     m.m22 = 1f - 2f * n.z * n.z; m.m23 = -2f * d * n.z;
        return m;
    }

    static Matrix4x4 WithFarPlane(Matrix4x4 proj, float far)
    {
        float a = proj.m22, b = proj.m23;
        if (Mathf.Abs(a - 1f) < 1e-6f) return proj;
        float near = b / (a - 1f);
        float oldFar = Mathf.Abs(a + 1f) < 1e-6f ? float.PositiveInfinity : b / (a + 1f);
        if (near <= 0f || far >= oldFar || far <= near * 1.01f) return proj;
        proj.m22 = -(far + near) / (far - near);
        proj.m23 = -2f * far * near / (far - near);
        return proj;
    }

    static Vector4 CameraSpacePlane(Matrix4x4 worldToCam, Vector3 pos, Vector3 normal, float offset)
    {
        Vector3 cpos = worldToCam.MultiplyPoint3x4(pos + normal * offset);
        Vector3 cnormal = worldToCam.MultiplyVector(normal).normalized;
        return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
    }

    static Matrix4x4 ObliqueProjection(Matrix4x4 proj, Vector4 clipPlane)
    {
        Vector4 q = proj.inverse * new Vector4(Mathf.Sign(clipPlane.x), Mathf.Sign(clipPlane.y), 1f, 1f);
        Vector4 c = clipPlane * (2f / Vector4.Dot(clipPlane, q));
        proj.m20 = c.x - proj.m30;
        proj.m21 = c.y - proj.m31;
        proj.m22 = c.z - proj.m32;
        proj.m23 = c.w - proj.m33;
        return proj;
    }
}
