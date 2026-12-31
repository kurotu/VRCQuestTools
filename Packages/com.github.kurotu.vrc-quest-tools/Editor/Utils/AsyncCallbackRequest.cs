using System;
using System.Runtime.ExceptionServices;
using UnityEngine;
using UnityEngine.Rendering;

#pragma warning disable SA1402

namespace KRT.VRCQuestTools.Utils
{
    /// <summary>
    /// Abstract class for async callback request.
    /// </summary>
    internal abstract class AsyncCallbackRequest
    {
        /// <summary>
        /// Wait for completion.
        /// </summary>
        internal abstract void WaitForCompletion();
    }

    /// <summary>
    /// Request with void result.
    /// </summary>
    internal class ResultRequest : AsyncCallbackRequest
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ResultRequest"/> class.
        /// </summary>
        /// <param name="completion">Completion callback.</param>
        internal ResultRequest(Action completion)
        {
            completion?.Invoke();
        }

        /// <inheritdoc/>
        internal override void WaitForCompletion()
        {
            // Do nothing
        }
    }

    /// <summary>
    /// Request with result.
    /// </summary>
    /// <typeparam name="T">Result type.</typeparam>
    internal class ResultRequest<T> : AsyncCallbackRequest
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ResultRequest{T}"/> class.
        /// </summary>
        /// <param name="result">Result value.</param>
        /// <param name="completion">Completion callback.</param>
        internal ResultRequest(T result, Action<T> completion)
        {
            completion?.Invoke(result);
        }

        /// <inheritdoc/>
        internal override void WaitForCompletion()
        {
            // Do nothing
        }
    }

    /// <summary>
    /// Request for GPU render texture readback.
    /// </summary>
    internal class TextureGPUReadbackRequest : AsyncCallbackRequest
    {
        private AsyncGPUReadbackRequest request;
        private ExceptionDispatchInfo exception;
        private bool isWaiting;

        /// <summary>
        /// Initializes a new instance of the <see cref="TextureGPUReadbackRequest"/> class.
        /// </summary>
        /// <param name="renderTexture">Render texture to readback.</param>
        /// <param name="useMipmap">Whether to use mip map for the result texture.</param>
        /// <param name="completion">Completion callback.</param>
        internal TextureGPUReadbackRequest(RenderTexture renderTexture, bool useMipmap, Action<Texture2D> completion)
            : this(renderTexture, useMipmap, false, completion)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="TextureGPUReadbackRequest"/> class.
        /// </summary>
        /// <param name="renderTexture">Render texture to readback.</param>
        /// <param name="useMipmap">Whether to use mip map for the result texture.</param>
        /// <param name="linear">Whether to use linear color space.</param>
        /// <param name="completion">Completion callback.</param>
        internal TextureGPUReadbackRequest(RenderTexture renderTexture, bool useMipmap, bool linear, Action<Texture2D> completion)
        {
            var width = renderTexture.width;
            var height = renderTexture.height;
            request = AsyncGPUReadback.Request(renderTexture, 0, TextureFormat.RGBA32, (req) =>
            {
                try
                {
                    var result = CreateTexture(req, renderTexture, width, height, useMipmap, linear);
                    completion?.Invoke(result);
                }
                catch (Exception e)
                {
                    // Unity only logs exceptions thrown from the readback callback, so keep it to rethrow from WaitForCompletion().
                    exception = ExceptionDispatchInfo.Capture(e);
                    if (!isWaiting)
                    {
                        // Unity completed the request by itself. Log the exception in case nobody waits for the request.
                        Debug.LogException(e);
                    }
                }
            });
        }

        /// <inheritdoc/>
        /// <remarks>Rethrows the exception when the readback or the completion callback failed.</remarks>
        internal override void WaitForCompletion()
        {
            isWaiting = true;
            request.WaitForCompletion();
            exception?.Throw();
        }

        private static Texture2D CreateTexture(AsyncGPUReadbackRequest req, RenderTexture renderTexture, int width, int height, bool useMipmap, bool linear)
        {
            if (req.hasError)
            {
                throw new InvalidOperationException("AsyncGPUReadback error");
            }
            var result = new Texture2D(width, height, TextureFormat.RGBA32, useMipmap, linear);
            if (useMipmap)
            {
                var mipmapCount = renderTexture.mipmapCount;
                for (int i = 0; i < mipmapCount; i++)
                {
                    using (var data = req.GetData<Color32>(i))
                    {
                        result.SetPixelData(data, i);
                    }
                }
            }
            else
            {
                using (var data = req.GetData<Color32>())
                {
                    result.LoadRawTextureData(data);
                }
            }
            result.Apply(true, true);
            return result;
        }
    }

    /// <summary>
    /// Request for CPU render texture readback.
    /// </summary>
    internal class TextureCPUReadbackRequest : AsyncCallbackRequest
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TextureCPUReadbackRequest"/> class.
        /// </summary>
        /// <param name="renderTexture">Render texture to readback.</param>
        /// <param name="useMipmap">Whether to use mip map for the result texture.</param>
        /// <param name="completion">Completion callback.</param>
        internal TextureCPUReadbackRequest(RenderTexture renderTexture, bool useMipmap, Action<Texture2D> completion)
            : this(renderTexture, useMipmap, false, completion)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="TextureCPUReadbackRequest"/> class.
        /// </summary>
        /// <param name="renderTexture">Render texture to readback.</param>
        /// <param name="useMipmap">Whether to use mip map for the result texture.</param>
        /// <param name="linear">Whether to use linear color space.</param>
        /// <param name="completion">Completion callback.</param>
        internal TextureCPUReadbackRequest(RenderTexture renderTexture, bool useMipmap, bool linear, Action<Texture2D> completion)
        {
            int width = renderTexture.width;
            int height = renderTexture.height;
            var result = new Texture2D(width, height, TextureFormat.RGBA32, useMipmap, linear);
            result.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            result.Apply(true, true);
            completion?.Invoke(result);
        }

        /// <inheritdoc/>
        internal override void WaitForCompletion()
        {
            // Do nothing
        }
    }
}
