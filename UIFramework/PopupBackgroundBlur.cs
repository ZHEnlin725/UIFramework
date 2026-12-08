using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>Captures the composed screen once, before the popup becomes visible.</summary>
[DisallowMultipleComponent]
public sealed class PopupBackgroundBlur : MonoBehaviour
{
    private static readonly int SourceIsScreenshot = Shader.PropertyToID("_SourceIsScreenshot");
    private static readonly int BlurStep = Shader.PropertyToID("_BlurStep");

    [SerializeField] private Shader blurShader;
    [SerializeField, Range(1, 8)] private int downsample = 4;
    [SerializeField, Range(0, 8)] private float blurRadius = 2f;
    [SerializeField, Range(1, 6)] private int blurIterations = 3;
    [SerializeField] private UnityEvent<RenderTexture> onSnapshotReady = new UnityEvent<RenderTexture>();

    private Coroutine pendingCapture;
    private Material blurMaterial;
    private RenderTexture cachedResult;
    private Action<RenderTexture> captureCompleted;

    public RenderTexture Snapshot { get; private set; }
    public UnityEvent<RenderTexture> OnSnapshotReady => onSnapshotReady;

    public void Capture() => TryCapture(null);

    public bool TryCapture(Action<RenderTexture> completed)
    {
        if (!isActiveAndEnabled || pendingCapture != null)
            return false;

        if (blurShader == null || !blurShader.isSupported)
        {
            Debug.LogError("Assign a supported Popup Background Blur shader.", this);
            return false;
        }

        if (blurMaterial == null)
            blurMaterial = new Material(blurShader) { hideFlags = HideFlags.HideAndDontSave };

        captureCompleted = completed;
        pendingCapture = StartCoroutine(CaptureAtEndOfFrame());
        return true;
    }

    // Detach the snapshot from the popup before returning it for reuse.
    public void ReleaseSnapshot()
    {
        if (pendingCapture != null)
        {
            StopCoroutine(pendingCapture);
            pendingCapture = null;
        }

        Snapshot = null;
        CompleteCapture(null);
    }

    private RenderTexture GetResultTexture(int width, int height)
    {
        if (cachedResult != null && (cachedResult.width != width || cachedResult.height != height))
            DestroyResultTexture();

        if (cachedResult == null)
        {
            cachedResult = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "Popup Background Snapshot",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        if (!cachedResult.IsCreated() && !cachedResult.Create())
            throw new InvalidOperationException("Could not create the popup background texture.");

        return cachedResult;
    }

    private void DestroyResultTexture()
    {
        Snapshot = null;
        if (cachedResult == null)
            return;

        cachedResult.Release();
        Destroy(cachedResult);
        cachedResult = null;
    }

    private IEnumerator CaptureAtEndOfFrame()
    {
        yield return new WaitForEndOfFrame();
        pendingCapture = null;

        int width = Mathf.Max(1, Screen.width);
        int height = Mathf.Max(1, Screen.height);
        int scale = Mathf.Max(1, downsample);
        int blurWidth = Mathf.Max(1, width / scale);
        int blurHeight = Mathf.Max(1, height / scale);

        var previousTarget = RenderTexture.active;
        RenderTexture screen = null;
        RenderTexture horizontal = null;
        RenderTexture captured = null;
        try
        {
            screen = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            horizontal = RenderTexture.GetTemporary(blurWidth, blurHeight, 0, RenderTextureFormat.ARGB32);
            screen.filterMode = horizontal.filterMode = FilterMode.Bilinear;
            screen.wrapMode = horizontal.wrapMode = TextureWrapMode.Clamp;

            var result = GetResultTexture(blurWidth, blurHeight);

            ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);
            var horizontalStep = new Vector4(blurRadius / blurWidth, 0f, 0f, 0f);
            var verticalStep = new Vector4(0f, blurRadius / blurHeight, 0f, 0f);
            int iterations = Mathf.Clamp(blurIterations, 1, 6);

            for (int i = 0; i < iterations; i++)
            {
                // Only the raw screen capture needs platform-specific UV handling.
                blurMaterial.SetFloat(SourceIsScreenshot, i == 0 ? 1f : 0f);
                blurMaterial.SetVector(BlurStep, horizontalStep);
                Graphics.Blit(i == 0 ? screen : result, horizontal, blurMaterial, 0);

                blurMaterial.SetFloat(SourceIsScreenshot, 0f);
                blurMaterial.SetVector(BlurStep, verticalStep);
                Graphics.Blit(horizontal, result, blurMaterial, 0);
            }

            Snapshot = captured = result;
        }
        catch (Exception ex)
        {
            Debug.LogException(ex, this);
        }
        finally
        {
            RenderTexture.active = previousTarget;
            if (horizontal != null)
                RenderTexture.ReleaseTemporary(horizontal);
            if (screen != null)
                RenderTexture.ReleaseTemporary(screen);
        }

        CompleteCapture(captured);
        if (captured != null && Snapshot == captured)
            onSnapshotReady.Invoke(captured);
    }

    private void CompleteCapture(RenderTexture texture)
    {
        var completed = captureCompleted;
        captureCompleted = null;
        completed?.Invoke(texture);
    }

    private void OnDisable()
    {
        ReleaseSnapshot();
        if (blurMaterial != null)
        {
            Destroy(blurMaterial);
            blurMaterial = null;
        }
    }

    private void OnDestroy() => DestroyResultTexture();
}
