using System;
using System.Collections;
using UnityEngine;

namespace ARTreasureHunt.Core
{
    /// <summary>
    /// Captures an in-memory clue photo from the live view for Player 1's visual hint.
    /// Never registers or feeds images to any runtime image tracking database.
    /// </summary>
    public sealed class CluePhotoCaptureService : MonoBehaviour
    {
        [Header("Capture Settings")]
        [SerializeField] [Range(128, 1024)] private int maxDimension = 512;
        [SerializeField] private CanvasGroup[] hudGroupsToHideDuringCapture;

        private bool _isCapturing;

        public bool IsCapturing => _isCapturing;

        public void CaptureCluePhoto(Action<Texture2D> onCaptured)
        {
            if (_isCapturing || !gameObject.activeInHierarchy)
            {
                onCaptured?.Invoke(null);
                return;
            }

            StartCoroutine(CaptureRoutine(onCaptured));
        }

        private IEnumerator CaptureRoutine(Action<Texture2D> onCaptured)
        {
            _isCapturing = true;

            float[] savedAlphas = null;
            if (hudGroupsToHideDuringCapture != null && hudGroupsToHideDuringCapture.Length > 0)
            {
                savedAlphas = new float[hudGroupsToHideDuringCapture.Length];
                for (int i = 0; i < hudGroupsToHideDuringCapture.Length; i++)
                {
                    if (hudGroupsToHideDuringCapture[i] != null)
                    {
                        savedAlphas[i] = hudGroupsToHideDuringCapture[i].alpha;
                        hudGroupsToHideDuringCapture[i].alpha = 0f;
                    }
                }
            }

            yield return new WaitForEndOfFrame();

            Texture2D fullFrame = null;
            Texture2D downscaled = null;

            try
            {
                fullFrame = ScreenCapture.CaptureScreenshotAsTexture();
                if (fullFrame != null)
                {
                    downscaled = DownscaleToMemoryTexture(fullFrame, maxDimension);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CluePhotoCaptureService] Failed to capture clue photo: {ex.Message}");
            }
            finally
            {
                if (fullFrame != null)
                {
                    Destroy(fullFrame);
                }

                if (hudGroupsToHideDuringCapture != null && savedAlphas != null)
                {
                    for (int i = 0; i < hudGroupsToHideDuringCapture.Length; i++)
                    {
                        if (hudGroupsToHideDuringCapture[i] != null)
                        {
                            hudGroupsToHideDuringCapture[i].alpha = savedAlphas[i];
                        }
                    }
                }

                _isCapturing = false;
            }

            onCaptured?.Invoke(downscaled);
        }

        private static Texture2D DownscaleToMemoryTexture(Texture2D source, int maxSide)
        {
            int srcW = source.width;
            int srcH = source.height;
            float scale = Mathf.Min(1f, (float)maxSide / Mathf.Max(srcW, srcH));
            int dstW = Mathf.Max(64, Mathf.RoundToInt(srcW * scale));
            int dstH = Mathf.Max(64, Mathf.RoundToInt(srcH * scale));

            RenderTexture rt = RenderTexture.GetTemporary(dstW, dstH, 0, RenderTextureFormat.ARGB32);
            RenderTexture prev = RenderTexture.active;
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;

                Texture2D result = new Texture2D(dstW, dstH, TextureFormat.RGB24, false);
                result.ReadPixels(new Rect(0, 0, dstW, dstH), 0, 0);
                result.Apply(false, false);
                result.name = $"CluePhoto_{DateTime.UtcNow:HHmmssfff}";
                return result;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
