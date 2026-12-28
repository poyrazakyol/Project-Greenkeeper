using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.Gameplay;
using Greenkeeper.Tools;
using UnityEngine;
using UnityEngine.UIElements;

namespace Greenkeeper.Debugging
{
    /// <summary>
    /// GPU cost of the graphics settings (M.10c). Development build only,
    /// started from the command line: "-gkBench &lt;folder&gt;". Runs the three
    /// presets over fixed camera points and then every option on its own
    /// against "Yüksek", then the heaviest day of M.10d (second stadium, rain,
    /// four sprinklers), writes bench.csv and one picture per setup (a shader
    /// stripped from the build shows there), and quits. Settings go through
    /// the channel only, so nothing is saved.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class PerfBenchmark : MonoBehaviour
    {
        private const string Argument = "-gkBench";
        private const float SettleSeconds = 0.8f;
        private const float MeasureSeconds = 2f;

        private static readonly (string Name, Vector3 Position, Vector3 Euler)[] Points =
        {
            ("orta", new Vector3(0f, 1.7f, 0f), new Vector3(8f, 90f, 0f)),
            ("kose", new Vector3(-50f, 1.7f, -31f), new Vector3(6f, 58f, 0f)),
            ("yakin", new Vector3(10f, 1.7f, 20f), new Vector3(40f, 200f, 0f))
        };

        private readonly FrameTiming[] _timings = new FrameTiming[1];
        private readonly StringBuilder _csv = new StringBuilder("setup;point;gpu_ms;frame_ms;frames\n");
        private string _folder;
        private int _point;
        private Camera _camera;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, Argument);
            if (at >= 0 && at + 1 < args.Length)
            {
                var bench = new GameObject(nameof(PerfBenchmark)).AddComponent<PerfBenchmark>();
                bench._folder = args[at + 1];
            }
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_folder);
            DebugHudVisibility.Hidden = true;
            yield return new WaitForSecondsRealtime(3f);
            _camera = Camera.main;
            foreach (UIDocument document in FindObjectsByType<UIDocument>())
            {
                document.rootVisualElement.style.display = DisplayStyle.None;
            }
            foreach (PerfHud hud in FindObjectsByType<PerfHud>())
            {
                hud.enabled = false; // it reads the same frame timings
            }
            var channel = Resources.FindObjectsOfTypeAll<SettingsEventChannelSO>().First();
            SettingsLimits limits = Resources.FindObjectsOfTypeAll<SettingsDefinitionSO>().First().ToLimits();
            GameSettings basis = limits.Defaults;
            basis.ResolutionWidth = 1920;
            basis.ResolutionHeight = 1080;
            basis.WindowMode = WindowModeOption.Borderless;
            basis.VSync = false;
            basis.FrameLimit = 0;

            var presets = new List<(string, GameSettings)>
            {
                ("Dusuk", limits.WithPreset(basis, GraphicsPreset.Low)),
                ("Orta", limits.WithPreset(basis, GraphicsPreset.Medium)),
                ("Yuksek", limits.WithPreset(basis, GraphicsPreset.High))
            };
            // Twice: the second round shows how much the clock of the GPU wanders.
            for (int round = 1; round <= 2; round++)
            {
                foreach ((string name, GameSettings settings) in presets)
                {
                    channel.Raise(settings);
                    for (_point = 0; _point < Points.Length; _point++)
                    {
                        yield return Measure(name + round, round == 1);
                    }
                }
            }
            _point = 1;
            foreach ((string name, GraphicsValues values) in Options(limits.High))
            {
                channel.Raise(limits.WithGraphics(basis, values));
                yield return Measure(name, true);
            }
            yield return HeaviestDay(channel, limits.WithPreset(basis, GraphicsPreset.High));
            Application.Quit();
        }

        private IEnumerator HeaviestDay(SettingsEventChannelSO channel, GameSettings high)
        {
            channel.Raise(high);
            var plans = FindAnyObjectByType<DayPlanController>();
            SprinklerTool sprinkler = FindAnyObjectByType<ToolController>().Sprinkler;
            FindAnyObjectByType<StadiumEnvironment>().SetTier(2);
            FindAnyObjectByType<TimeSystem>().Paused = false; // sprinklers run on game time
            for (int round = 1; round <= 2; round++)
            {
                plans.DebugSetWeather(WeatherKind.Clear);
                yield return new WaitForSecondsRealtime(3f); // the sky fades over
                yield return AllPoints("K2acik" + round, round == 1);
                plans.DebugSetWeather(WeatherKind.Rain);
                yield return new WaitForSecondsRealtime(3f);
                yield return AllPoints("K2yagmur" + round, round == 1);
                sprinkler.SetKit(Resources.FindObjectsOfTypeAll<SprinklerDefinitionSO>().OrderByDescending(k => k.count).First());
                sprinkler.Set.Restore(new[]
                {
                    new Vector2(12f, 0f), new Vector2(-38f, -20f), new Vector2(6f, 10f), new Vector2(25f, 6f)
                }, 0f);
                yield return new WaitForSecondsRealtime(2f);
                yield return AllPoints("K2yagmurFiskiye" + round, round == 1);
                sprinkler.Set.Clear();
            }
        }

        private IEnumerator AllPoints(string setup, bool picture)
        {
            for (_point = 0; _point < Points.Length; _point++)
            {
                yield return Measure(setup, picture);
            }
            _point = 0; // LateUpdate holds the camera between the setups too
        }

        private static IEnumerable<(string, GraphicsValues)> Options(GraphicsValues high)
        {
            GraphicsValues g = high;
            yield return ("hepsi", g);
            g = high; g.GrassDensity = 0f; yield return ("cim0", g);
            g = high; g.GrassDensity = 0.5f; yield return ("cim50", g);
            foreach (ShadowQualityLevel level in new[] { ShadowQualityLevel.Off, ShadowQualityLevel.Hard, ShadowQualityLevel.SoftLow })
            {
                g = high; g.Shadows = level; yield return ("golge" + level, g);
            }
            foreach (int samples in new[] { 1, 2, 8 })
            {
                g = high; g.AntiAliasing = samples; yield return ("msaa" + samples, g);
            }
            g = high; g.RenderScale = 0.5f; yield return ("olcek50", g);
            g = high; g.RenderScale = 0.75f; yield return ("olcek75", g);
            g = high; g.AmbientOcclusion = false; yield return ("ssao0", g);
            g = high; g.Bloom = false; yield return ("bloom0", g);
            g = high; g.Vignette = false; yield return ("vignette0", g);
            g = high; g.Wind = 0f; yield return ("ruzgar0", g);
            yield return ("hepsi2", high);
        }

        private IEnumerator Measure(string setup, bool picture)
        {
            yield return new WaitForSecondsRealtime(SettleSeconds);
            var gpu = new List<double>();
            float start = Time.realtimeSinceStartup;
            int frames = Time.frameCount;
            while (Time.realtimeSinceStartup - start < MeasureSeconds)
            {
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, _timings) > 0 && _timings[0].gpuFrameTime > 0)
                {
                    gpu.Add(_timings[0].gpuFrameTime);
                }
                yield return null;
            }
            float elapsed = Time.realtimeSinceStartup - start;
            frames = Time.frameCount - frames;
            gpu.Sort();
            double median = gpu.Count > 0 ? gpu[gpu.Count / 2] : -1;
            _csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0};{1};{2:F2};{3:F2};{4};{5}x{6}",
                setup, Points[_point].Name, median, elapsed * 1000f / frames, frames, Screen.width, Screen.height));
            File.WriteAllText(Path.Combine(_folder, "bench.csv"), _csv.ToString());
            if (picture)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(_folder, setup + "_" + Points[_point].Name + ".png"));
                yield return null;
                yield return null;
            }
        }

        private void LateUpdate()
        {
            if (_camera != null)
            {
                _camera.transform.SetPositionAndRotation(Points[_point].Position, Quaternion.Euler(Points[_point].Euler));
            }
        }
    }
}
