using System;
using System.Collections.Generic;
using System.Globalization;
using Greenkeeper.Core;
using Greenkeeper.Gameplay;
using UnityEngine.InputSystem;

namespace Greenkeeper.UI
{
    public enum SettingKind
    {
        /// <summary>◄ value ►</summary>
        Choice,
        /// <summary>Segmented bar and value.</summary>
        Bar,
        /// <summary>KAPALI | AÇIK</summary>
        Switch,
        /// <summary>Read-only key name (controls list).</summary>
        Key
    }

    public enum PerformanceCost
    {
        None,
        Low,
        Medium,
        High
    }

    /// <summary>What the rows need besides the settings themselves.</summary>
    public sealed class SettingsContext
    {
        public SettingsDefinitionSO Definition;
        public SettingsLimits Limits;
        public MonitorModes Monitor;
        /// <summary>The player's own mix, so trying a preset does not lose it.</summary>
        public GraphicsValues? OwnMix;

        public SettingsContext(SettingsDefinitionSO definition)
        {
            Definition = definition;
            Limits = definition.ToLimits();
        }
    }

    /// <summary>
    /// One line of the settings screen. Every setting is a list of steps, so
    /// arrows, bars and switches share one code path: how many steps, which
    /// one is active, its text, and the settings with another step.
    /// </summary>
    public sealed class SettingRow
    {
        public string Id;
        public string Label;
        public string Description;
        public SettingKind Kind;
        public PerformanceCost Cost;
        /// <summary>Resolution and window mode: kept only after "Bu ayarı koru?".</summary>
        public bool NeedsConfirmation;
        public Func<SettingsContext, GameSettings, int> Count;
        public Func<SettingsContext, GameSettings, int> Index;
        public Func<SettingsContext, GameSettings, int, string> Text;
        public Func<SettingsContext, GameSettings, int, GameSettings> With;
        public Func<GameSettings, bool> Enabled = _ => true;
    }

    public sealed class SettingsTab
    {
        public string Id;
        public string Label;
        public string Summary;
        public IReadOnlyList<SettingRow> Rows;
        /// <summary>Puts this tab's settings back to their defaults; null when there is nothing to reset.</summary>
        public Func<SettingsContext, GameSettings, GameSettings> Reset;
    }

    /// <summary>
    /// Every line of the settings screen (M.10c): name, explanation, cost and
    /// how it changes the settings. No UI in here; EditMode tests walk it.
    /// </summary>
    public static class SettingsCatalog
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        public static List<SettingsTab> Build(InputActionAsset actions) => new List<SettingsTab>
        {
            Display(), Graphics(), Sound(), Gameplay(), Controls(actions)
        };

        // -------------------------------------------------------------- display

        private static SettingsTab Display() => new SettingsTab
        {
            Id = "display",
            Label = "GÖRÜNTÜ",
            Summary = "Ekran, pencere ve arayüz.",
            Rows = new[]
            {
                new SettingRow
                {
                    Id = "resolution", Label = "ÇÖZÜNÜRLÜK", Kind = SettingKind.Choice, Cost = PerformanceCost.High, NeedsConfirmation = true,
                    Description = "Oyunun çizildiği boyut. Liste, pencerenin açık olduğu monitöre göre gelir. Düşük çözünürlük hızlandırır ama görüntüyü yumuşatır.",
                    Count = (c, s) => DisplaySettings.Choices(s.WindowMode, c.Monitor).Count,
                    Index = (c, s) =>
                    {
                        ScreenSize now = DisplaySettings.Resolve(s, c.Monitor);
                        return DisplaySettings.Choices(s.WindowMode, c.Monitor).FindIndex(m => m.SameSize(now));
                    },
                    Text = (c, s, i) => DisplaySettings.Choices(s.WindowMode, c.Monitor)[i].ToString(),
                    With = (c, s, i) =>
                    {
                        ScreenSize size = DisplaySettings.Choices(s.WindowMode, c.Monitor)[i];
                        // "The monitor's own size" is stored as such, so it is right on the other monitor too.
                        bool native = size.SameSize(c.Monitor.Native);
                        s.ResolutionWidth = native ? 0 : size.Width;
                        s.ResolutionHeight = native ? 0 : size.Height;
                        return s;
                    }
                },
                Choice("window-mode", "PENCERE MODU", PerformanceCost.Low,
                    "Tam ekran en düşük gecikmeyi verir. Kenarlıksız, başka pencereye geçmeyi hızlandırır. Pencere, oyunu masaüstünde gösterir.",
                    new[] { "TAM EKRAN", "KENARLIKSIZ", "PENCERE" },
                    s => (int)s.WindowMode, (s, i) => { s.WindowMode = (WindowModeOption)i; return s; }, needsConfirmation: true),
                Switch("vsync", "DİKEY EŞİTLEME (VSYNC)", PerformanceCost.Low,
                    "Kareleri ekranın yenilemesine eşitler, yırtılmayı önler. Kapatınca kare hızı artabilir, ekran kartı daha çok ısınır.",
                    s => s.VSync, (s, on) => { s.VSync = on; return s; }),
                FrameLimit(),
                Bar("brightness", "PARLAKLIK", PerformanceCost.None,
                    "Oyun görüntüsünü açar ya da koyulaştırır. Ortası tasarlanan ışıktır; akşam saatleri karanlık geliyorsa biraz artır.",
                    (0f, 100f, 5f), Percent, s => s.Brightness, (s, v) => { s.Brightness = v; return s; }),
                new SettingRow
                {
                    Id = "ui-scale", Label = "ARAYÜZ BOYUTU", Kind = SettingKind.Choice,
                    Description = "Yazıların, panellerin ve oyun içi göstergelerin boyutu.",
                    Count = (c, s) => c.Definition.uiScales.Length,
                    Index = (c, s) => Nearest(c.Definition.uiScales, s.UiScale),
                    Text = (c, s, i) => Percent(c.Definition.uiScales[i] * 100f),
                    With = (c, s, i) => { s.UiScale = c.Definition.uiScales[i]; return s; }
                }
            },
            Reset = (c, s) =>
            {
                GameSettings d = c.Limits.Defaults;
                s.ResolutionWidth = d.ResolutionWidth;
                s.ResolutionHeight = d.ResolutionHeight;
                s.WindowMode = d.WindowMode;
                s.VSync = d.VSync;
                s.FrameLimit = d.FrameLimit;
                s.Brightness = d.Brightness;
                s.UiScale = d.UiScale;
                return s;
            }
        };

        private static SettingRow FrameLimit() => new SettingRow
        {
            Id = "frame-limit", Label = "KARE SINIRI", Kind = SettingKind.Choice, Cost = PerformanceCost.None,
            Description = "Saniyedeki en fazla kare. Sınır, ısıyı ve fan sesini azaltır. VSync açıkken kullanılmaz.",
            Enabled = s => !s.VSync,
            Count = (c, s) => c.Definition.frameLimits.Length,
            Index = (c, s) => Nearest(Array.ConvertAll(c.Definition.frameLimits, Unlimited), Unlimited(s.FrameLimit)),
            Text = (c, s, i) => s.VSync ? "VSYNC'E BAĞLI" : c.Definition.frameLimits[i] == 0 ? "SINIRSIZ" : c.Definition.frameLimits[i] + " KARE",
            With = (c, s, i) => { s.FrameLimit = c.Definition.frameLimits[i]; return s; }
        };

        private static float Unlimited(int limit) => limit == 0 ? 100000f : limit;

        // ------------------------------------------------------------- graphics

        private static readonly int[] Samples = { 1, 2, 4, 8 };

        private static SettingsTab Graphics() => new SettingsTab
        {
            Id = "graphics",
            Label = "GRAFİK",
            Summary = "Görüntü kalitesi ve hız.",
            Rows = new[]
            {
                new SettingRow
                {
                    Id = "preset", Label = "HAZIR AYAR", Kind = SettingKind.Choice, Cost = PerformanceCost.High,
                    Description = "Aşağıdaki ayarların hepsini birden seçer. Birini elle değiştirirsen Özel olur. Düşük'te de biçme şeritleri ve çizgiler okunur.",
                    Count = (c, s) => 4,
                    Index = (c, s) => (int)s.Preset,
                    Text = (c, s, i) => new[] { "DÜŞÜK", "ORTA", "YÜKSEK", "ÖZEL" }[i],
                    With = (c, s, i) =>
                    {
                        s = c.Limits.WithPreset(s, (GraphicsPreset)i);
                        if (s.Preset == GraphicsPreset.Custom && c.OwnMix.HasValue)
                        {
                            s.Graphics = c.OwnMix.Value;
                        }
                        return s;
                    }
                },
                GraphicsBar("grass", "ÇİM YOĞUNLUĞU", PerformanceCost.High,
                    "Sahadaki çim yaprağı sayısı. Azaltmak en çok kazandıran ayardır; biçme deseni zeminde de görünür.",
                    (0f, 100f, 10f), g => g.GrassDensity * 100f, (g, v) => { g.GrassDensity = v / 100f; return g; }),
                GraphicsChoice("shadows", "GÖLGE KALİTESİ", PerformanceCost.Low,
                    "Ağaç, kale ve aletlerin gölgesi. Düşük seviyede gölge kenarı serttir.",
                    new[] { "KAPALI", "DÜŞÜK", "ORTA", "YÜKSEK" },
                    g => (int)g.Shadows, (g, i) => { g.Shadows = (ShadowQualityLevel)i; return g; }),
                GraphicsChoice("anti-aliasing", "KENAR YUMUŞATMA", PerformanceCost.Medium,
                    "Çim yapraklarındaki, filelerdeki ve çizgilerdeki tırtığı azaltır (MSAA).",
                    new[] { "KAPALI", "2×", "4×", "8×" },
                    g => Array.IndexOf(Samples, g.AntiAliasing), (g, i) => { g.AntiAliasing = Samples[i]; return g; }),
                GraphicsBar("render-scale", "RENDER ÖLÇEĞİ", PerformanceCost.High,
                    "Üç boyutlu görüntü bu oranda çizilip ekrana büyütülür. Yazılar hep net kalır.",
                    (50f, 100f, 5f), g => g.RenderScale * 100f, (g, v) => { g.RenderScale = v / 100f; return g; }),
                GraphicsSwitch("ssao", "KÖŞE GÖLGELERİ (SSAO)", PerformanceCost.Medium,
                    "Nesnelerin birleştiği köşelere yumuşak gölge ekler; alet ve çim yere daha iyi oturur.",
                    g => g.AmbientOcclusion, (g, on) => { g.AmbientOcclusion = on; return g; }),
                GraphicsSwitch("bloom", "IŞIK PARLAMASI (BLOOM)", PerformanceCost.Low,
                    "Projektörlerin ve parlak gökyüzünün çevresine yumuşak ışık yayar.",
                    g => g.Bloom, (g, on) => { g.Bloom = on; return g; }),
                GraphicsSwitch("vignette", "KENAR KARARTMASI", PerformanceCost.None,
                    "Görüntünün köşelerini hafifçe koyulaştırır (vignette).",
                    g => g.Vignette, (g, on) => { g.Vignette = on; return g; }),
                GraphicsBar("wind", "RÜZGÂR", PerformanceCost.None,
                    "Çimin, yaprakların, bayrakların ve filelerin sallanma miktarı. Hareket rahatsız ediyorsa azalt.",
                    (0f, 100f, 10f), g => g.Wind, (g, v) => { g.Wind = v; return g; }),
                GraphicsBar("work-effects", "İŞ EFEKTİ YOĞUNLUĞU", PerformanceCost.Low,
                    "Biçerken uçuşan kırpıntı, hortum suyu, toprak ve ıslak boya miktarı.",
                    (0f, 100f, 10f), g => g.WorkEffects, (g, v) => { g.WorkEffects = v; return g; })
            },
            Reset = (c, s) => c.Limits.WithPreset(s, c.Limits.Defaults.Preset)
        };

        // ---------------------------------------------------------------- sound

        private static SettingsTab Sound() => new SettingsTab
        {
            Id = "sound",
            Label = "SES",
            Summary = "Ses düzeyleri.",
            Rows = new[]
            {
                Volume("volume-master", "ANA SES", "Bütün seslerin toplam düzeyi.",
                    s => s.MasterVolume, (s, v) => { s.MasterVolume = v; return s; }),
                Volume("volume-music", "MÜZİK", "Menü ve oyun müziğinin düzeyi.",
                    s => s.MusicVolume, (s, v) => { s.MusicVolume = v; return s; }),
                Volume("volume-effects", "EFEKTLER", "Biçme makinesi, çatal ve öbür aletlerin sesi.",
                    s => s.EffectsVolume, (s, v) => { s.EffectsVolume = v; return s; }),
                Volume("volume-ambience", "ORTAM", "Rüzgâr ve stadyum çevresinin sesi.",
                    s => s.AmbienceVolume, (s, v) => { s.AmbienceVolume = v; return s; }),
                Volume("volume-interface", "ARAYÜZ", "Mühür ve menü sesleri.",
                    s => s.InterfaceVolume, (s, v) => { s.InterfaceVolume = v; return s; }),
                Switch("mute-background", "ARKA PLANDA SUSTUR", PerformanceCost.None,
                    "Başka bir pencereye geçtiğinde oyunun sesi kesilir, dönünce geri gelir.",
                    s => s.MuteInBackground, (s, on) => { s.MuteInBackground = on; return s; })
            },
            Reset = (c, s) =>
            {
                GameSettings d = c.Limits.Defaults;
                s.MasterVolume = d.MasterVolume;
                s.MusicVolume = d.MusicVolume;
                s.EffectsVolume = d.EffectsVolume;
                s.AmbienceVolume = d.AmbienceVolume;
                s.InterfaceVolume = d.InterfaceVolume;
                s.MuteInBackground = d.MuteInBackground;
                return s;
            }
        };

        // ------------------------------------------------------------- gameplay

        private static SettingsTab Gameplay() => new SettingsTab
        {
            Id = "gameplay",
            Label = "OYNANIŞ",
            Summary = "Kamera, fare ve göstergeler.",
            Rows = new[]
            {
                new SettingRow
                {
                    Id = "fov", Label = "GÖRÜŞ AÇISI (FOV)", Kind = SettingKind.Bar, Cost = PerformanceCost.Low,
                    Description = "Aynı anda görülen alan. Geniş açı daha çok saha gösterir, uzağı küçültür.",
                    Count = (c, s) => Steps(c.Limits.FovMin, c.Limits.FovMax, 1f),
                    Index = (c, s) => StepOf(s.FieldOfViewDeg, c.Limits.FovMin, c.Limits.FovMax, 1f),
                    Text = (c, s, i) => FormatFov(c.Limits.FovMin + i),
                    With = (c, s, i) => { s.FieldOfViewDeg = c.Limits.FovMin + i; return s; }
                },
                new SettingRow
                {
                    Id = "sensitivity", Label = "FARE HASSASİYETİ", Kind = SettingKind.Bar,
                    Description = "Fare hareketinin kamerayı ne kadar döndürdüğü.",
                    Count = (c, s) => Steps(c.Limits.SensitivityMin, c.Limits.SensitivityMax, 0.1f),
                    Index = (c, s) => StepOf(s.MouseSensitivity, c.Limits.SensitivityMin, c.Limits.SensitivityMax, 0.1f),
                    Text = (c, s, i) => FormatSensitivity(ValueOf(i, c.Limits.SensitivityMin, 0.1f)),
                    With = (c, s, i) => { s.MouseSensitivity = ValueOf(i, c.Limits.SensitivityMin, 0.1f); return s; }
                },
                Switch("invert-y", "Y EKSENİNİ TERS ÇEVİR", PerformanceCost.None,
                    "Fareyi ileri itince aşağı bakarsın.",
                    s => s.InvertY, (s, on) => { s.InvertY = on; return s; }),
                Bar("camera-shake", "KAMERA TİTREŞİMİ", PerformanceCost.None,
                    "Yürürken ve biçerken kameranın hafif oynaması. Mide bulandırıyorsa kapat.",
                    (0f, 100f, 10f), Percent, s => s.CameraShake, (s, v) => { s.CameraShake = v; return s; }),
                Switch("key-hints", "TUŞ İPUÇLARI", PerformanceCost.None,
                    "Oyun içindeki tuş yazılarını gösterir. Kapatınca sepet, kesim boyu ve saha notları yine görünür.",
                    s => s.ShowKeyHints, (s, on) => { s.ShowKeyHints = on; return s; }),
                Choice("pitch-view", "SAHA GÖRÜNÜMÜ TUŞU", PerformanceCost.None,
                    "Sahanın durumunu renklerle gösteren tuş basılı mı tutulsun, bir basışta mı açılıp kapansın.",
                    new[] { "BASILI TUT", "AÇ / KAPA" },
                    s => s.PitchViewToggle ? 1 : 0, (s, i) => { s.PitchViewToggle = i == 1; return s; })
            },
            Reset = (c, s) =>
            {
                GameSettings d = c.Limits.Defaults;
                s.FieldOfViewDeg = d.FieldOfViewDeg;
                s.MouseSensitivity = d.MouseSensitivity;
                s.InvertY = d.InvertY;
                s.CameraShake = d.CameraShake;
                s.ShowKeyHints = d.ShowKeyHints;
                s.PitchViewToggle = d.PitchViewToggle;
                return s;
            }
        };

        // ------------------------------------------------------------- controls

        /// <summary>Player map actions in list order (test: none may be missing).</summary>
        public static readonly (string Action, string Label, string Description)[] PlayerActions =
        {
            ("Move", "YÜRÜ", "İleri, sola, geri, sağa."),
            ("Look", "ETRAFA BAK", "Kamerayı döndürür. Hassasiyeti Oynanış sekmesinde."),
            ("Sprint", "HIZLI YÜRÜ", "Basılı tutarken hızlanırsın."),
            ("UseTool", "ALETİ KULLAN", "Basılı tut: biç, çizgi çek, sula ya da onar."),
            ("ToolSlot1", "BİÇME MAKİNESİ", "Çimi keser, kırpıntı sepette toplanır."),
            ("ToolSlot2", "ÇİZGİ ARABASI", "Saha çizgilerini boyar."),
            ("ToolSlot3", "HORTUM", "Kuru bölgeleri sular."),
            ("ToolSlot4", "DİVOT ÇATALI", "Hasarlı ve kel noktaları onarır."),
            ("ToolSlot5", "FISKİYE", "Dükkândan alınca açılır. Yere konur, çevresini kendi sular."),
            ("ToolWheel", "SONRAKİ ALET", "Aletler arasında sırayla geçer."),
            ("HeightAdjust", "KESİM BOYU / BASINÇ", "Biçme makinesinde kesim boyunu, hortumda basıncı değiştirir."),
            ("Interact", "BOŞALT / DOLDUR / TOPLA", "Basılı tut: sepeti boşaltır, kulübede depoyu doldurur, fıskiyeyi toplar. Sabah notunu da kapatır."),
            ("Tablet", "SAHA GÖRÜNÜMÜ", "Sahayı elindeki alete göre renklendirir."),
            ("TimeScale", "SAATİ HIZLANDIR", "Gün saatinin hızını değiştirir."),
            ("EndDay", "GÜNÜ BİTİR", "Basılı tut. Maç günü denetimi ve maçı başlatır."),
            ("Respawn", "BAŞA DÖN", "Basılı tut. Sahanın ortasına dönersin.")
        };

        private static SettingsTab Controls(InputActionAsset actions)
        {
            var rows = new List<SettingRow>();
            foreach ((string action, string label, string description) in PlayerActions)
            {
                rows.Add(Key("key-" + action, label, KeyNames.Of(actions, action), description));
            }
            rows.Add(Key("key-shop", "DÜKKÂN", KeyNames.Shop, "Dükkânı açar ve kapatır."));
            rows.Add(Key("key-pause", "DURAKLAT / GERİ", KeyNames.Back, "Oyunu duraklatır; menülerde bir adım geri gider."));
            rows.Add(Key("key-confirm", "MENÜDE ONAYLA", KeyNames.Confirm, "Seçili düğmeye ya da ekranın ana düğmesine basar."));
            return new SettingsTab
            {
                Id = "controls",
                Label = "KONTROLLER",
                Summary = "Oyundaki bütün tuşlar.",
                Rows = rows
            };
        }

        // -------------------------------------------------------------- helpers

        public static string FormatFov(float deg) => Math.Round(deg).ToString("0", Tr) + "°";
        public static string FormatSensitivity(float m) => m.ToString("0.0", Tr) + "×";
        public static string FormatVolume(float v) => Math.Round(v).ToString("0", Tr);
        private static string Percent(float v) => "%" + Math.Round(v).ToString("0", Tr);

        private static int Steps(float min, float max, float step) => (int)Math.Round((max - min) / step) + 1;

        private static int StepOf(float value, float min, float max, float step) =>
            Math.Min(Math.Max((int)Math.Round((value - min) / step), 0), Steps(min, max, step) - 1);

        /// <summary>Rounded to a hundredth, so 0.1 steps do not store 0.70000005.</summary>
        private static float ValueOf(int index, float min, float step) => (float)Math.Round(min + index * step, 2);

        private static int Nearest(float[] values, float value)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
            {
                if (Math.Abs(values[i] - value) < Math.Abs(values[best] - value))
                {
                    best = i;
                }
            }
            return best;
        }

        private static SettingRow Choice(string id, string label, PerformanceCost cost, string description, string[] names,
            Func<GameSettings, int> get, Func<GameSettings, int, GameSettings> set, bool needsConfirmation = false) => new SettingRow
        {
            Id = id, Label = label, Description = description, Kind = SettingKind.Choice, Cost = cost, NeedsConfirmation = needsConfirmation,
            Count = (c, s) => names.Length,
            Index = (c, s) => get(s),
            Text = (c, s, i) => names[i],
            With = (c, s, i) => set(s, i)
        };

        private static SettingRow Switch(string id, string label, PerformanceCost cost, string description,
            Func<GameSettings, bool> get, Func<GameSettings, bool, GameSettings> set)
        {
            SettingRow row = Choice(id, label, cost, description, new[] { "KAPALI", "AÇIK" }, s => get(s) ? 1 : 0, (s, i) => set(s, i == 1));
            row.Kind = SettingKind.Switch;
            return row;
        }

        private static SettingRow Bar(string id, string label, PerformanceCost cost, string description,
            (float Min, float Max, float Step) range, Func<float, string> format,
            Func<GameSettings, float> get, Func<GameSettings, float, GameSettings> set) => new SettingRow
        {
            Id = id, Label = label, Description = description, Kind = SettingKind.Bar, Cost = cost,
            Count = (c, s) => Steps(range.Min, range.Max, range.Step),
            Index = (c, s) => StepOf(get(s), range.Min, range.Max, range.Step),
            Text = (c, s, i) => format(ValueOf(i, range.Min, range.Step)),
            With = (c, s, i) => set(s, ValueOf(i, range.Min, range.Step))
        };

        private static SettingRow Volume(string id, string label, string description,
            Func<GameSettings, float> get, Func<GameSettings, float, GameSettings> set) =>
            Bar(id, label, PerformanceCost.None, description, (0f, 100f, 5f), FormatVolume, get, set);

        /// <summary>A change of one graphics value also moves the preset to Özel (or back).</summary>
        private static SettingRow ForGraphics(SettingRow row)
        {
            Func<SettingsContext, GameSettings, int, GameSettings> set = row.With;
            row.With = (c, s, i) =>
            {
                s = c.Limits.WithGraphics(s, set(c, s, i).Graphics);
                if (s.Preset == GraphicsPreset.Custom)
                {
                    c.OwnMix = s.Graphics;
                }
                return s;
            };
            return row;
        }

        private static SettingRow GraphicsBar(string id, string label, PerformanceCost cost, string description,
            (float, float, float) range, Func<GraphicsValues, float> get, Func<GraphicsValues, float, GraphicsValues> set) =>
            ForGraphics(Bar(id, label, cost, description, range, Percent, s => get(s.Graphics),
                (s, v) => { s.Graphics = set(s.Graphics, v); return s; }));

        private static SettingRow GraphicsChoice(string id, string label, PerformanceCost cost, string description, string[] names,
            Func<GraphicsValues, int> get, Func<GraphicsValues, int, GraphicsValues> set) =>
            ForGraphics(Choice(id, label, cost, description, names, s => get(s.Graphics),
                (s, i) => { s.Graphics = set(s.Graphics, i); return s; }));

        private static SettingRow GraphicsSwitch(string id, string label, PerformanceCost cost, string description,
            Func<GraphicsValues, bool> get, Func<GraphicsValues, bool, GraphicsValues> set) =>
            ForGraphics(Switch(id, label, cost, description, s => get(s.Graphics),
                (s, on) => { s.Graphics = set(s.Graphics, on); return s; }));

        private static SettingRow Key(string id, string label, string key, string description) => new SettingRow
        {
            Id = id, Label = label, Description = description, Kind = SettingKind.Key,
            Count = (c, s) => 1,
            Index = (c, s) => 0,
            Text = (c, s, i) => key,
            With = (c, s, i) => s
        };
    }
}
