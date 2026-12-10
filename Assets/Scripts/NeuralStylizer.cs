using Unity.InferenceEngine;
using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Runs a small image-to-image style network on camera frames, on the headset, with no network access. One frame at a time:
    /// the caller hands in a picture (display values) together with the camera rotation it was captured at; the network
    /// runs a few layers per rendered frame (like the person detector) so rendering never stalls, and when it is done the
    /// stylised picture and the rotation of ITS capture are available. The overlay then draws the picture by that capture
    /// rotation, so it stays glued to the room while the head moves, whatever the network's latency. The model is the
    /// ONNX Model Zoo fast neural style network (input RGB 0..255, output the same size).
    /// Privacy: frames only go to the GPU; nothing is stored or sent.
    /// </summary>
    public class NeuralStylizer
    {
        readonly Worker worker;
        readonly RenderTexture input;
        readonly int width, height, layersPerFrame;
        bool busy;

        /// <summary>The stylised picture (display values 0..1, same aspect as the input). Valid once <see cref="HasResult"/>.</summary>
        public RenderTexture Result { get; }
        /// <summary>Camera rotation (world to camera) at the moment the stylised frame was captured.</summary>
        public Matrix4x4 ResultRotation { get; private set; } = Matrix4x4.identity;
        public bool HasResult { get; private set; }
        public bool Busy => busy;
        /// <summary>Seconds the last network run took from start to finish, and how many results have arrived.</summary>
        public float LastSeconds { get; private set; }
        public int Version { get; private set; }

        public NeuralStylizer(ModelAsset model, int width, int height, int layersPerFrame)
        {
            this.width = width;
            this.height = height;
            this.layersPerFrame = Mathf.Max(1, layersPerFrame);

            // The network wants 0..255 and answers 0..255: wrap it so the rest of the app works with 0..1.
            var source = ModelLoader.Load(model);
            var graph = new FunctionalGraph();
            var inputs = graph.AddInputs(source);
            var outputs = Functional.Forward(source, new[] { inputs[0] * 255f });
            var picture = Functional.Clamp(outputs[0] * (1f / 255f), 0f, 1f);
            worker = new Worker(graph.Compile(picture), BackendType.GPUCompute);

            input = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                { name = "NeuralInput", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            input.Create();
            Result = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                { name = "NeuralResult", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Result.Create();
        }

        /// <summary>Starts a run on `picture` (display values) captured at `captureRotation`. Ignored while a run is in progress.</summary>
        public async void Run(Texture picture, Matrix4x4 captureRotation)
        {
            if (busy || worker == null) return;
            busy = true;
            var started = Time.realtimeSinceStartup;
            try
            {
                Graphics.Blit(picture, input);
                using var tensor = new Tensor<float>(new TensorShape(1, 3, height, width));
                TextureConverter.ToTensor(input, tensor, default);
                var steps = worker.ScheduleIterable(tensor);
                var layer = 0;
                while (steps.MoveNext())
                    if (++layer % layersPerFrame == 0) await Awaitable.NextFrameAsync();

                var output = worker.PeekOutput() as Tensor<float>;
                if (output != null)
                {
                    TextureConverter.RenderToTexture(output, Result, default);
                    ResultRotation = captureRotation;
                    HasResult = true;
                    Version++;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Floret] neural stylizer: " + e.Message);
            }
            finally
            {
                LastSeconds = Time.realtimeSinceStartup - started;
                busy = false;
            }
        }

        public void Dispose()
        {
            worker?.Dispose();
            if (input != null) { input.Release(); Object.Destroy(input); }
            if (Result != null) { Result.Release(); Object.Destroy(Result); }
        }
    }
}
