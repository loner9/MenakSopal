using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MenakSopal.EditorTools
{
    public static class AndroidBenchmarkBuilder
    {
        private const string OutputDir = "Builds/Android";
        private const string Arm64ApkPath = "Builds/Android/MenakSopal_arm64.apk";
        private const string Arm64ReportPath = "Builds/Android/build_report_arm64.json";
        private const string BenchApkPath = "Builds/Android/MenakSopal_benchmark.apk";
        private const string BenchReportPath = "Builds/Android/build_report_benchmark.json";
        private const string BenchmarkDefine = "MENAK_BENCHMARK_APK";

        private static readonly string[] PlayableScenesInOrder =
        {
            "Assets/Scenes/MainMenu.unity",
            "Assets/Scenes/SceneAwal.unity",
            "Assets/Scenes/SceneBangunDam.unity",
            "Assets/Scenes/SceneDesaKrandon.unity",
            "Assets/Scenes/SpiritualPlane.unity",
            "Assets/Scenes/RunScene.unity",
            "Assets/Scenes/CreditScene.unity"
        };

        [Serializable]
        public class CategorySize
        {
            public string category;
            public ulong bytes;
            public double sizeMB;
            public int count;
        }

        [Serializable]
        public class AssetSizeEntry
        {
            public string path;
            public string category;
            public ulong bytes;
            public double sizeMB;
        }

        [Serializable]
        public class AndroidBuildReportJson
        {
            public string buildName;
            public string timestampUtc;
            public string unityVersion;
            public string result;
            public string outputPath;
            public string applicationIdentifier;
            public string architecture;
            public string scriptingBackend;
            public bool developmentBuild;
            public int minSdkVersion;
            public int targetSdkVersion;
            public string managedStrippingLevel;
            public string extraDefines;
            public double buildDurationSeconds;
            public long apkFileSizeBytes;
            public double apkFileSizeMB;
            public ulong reportTotalSizeBytes;
            public double reportTotalSizeMB;
            public int totalErrors;
            public int totalWarnings;
            public List<string> scenes = new List<string>();
            public List<CategorySize> packedAssetsByCategory = new List<CategorySize>();
            public List<CategorySize> outputFilesByCategory = new List<CategorySize>();
            public List<AssetSizeEntry> topLargestPackedAssets = new List<AssetSizeEntry>();
        }

        [MenuItem("Tools/Benchmark/Build ARM64 Release APK")]
        public static void BuildArm64ReleaseApk()
        {
            var enabledScenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                .Select(s => s.path)
                .ToArray();

            BuildAndroidApk(
                buildName: "MenakSopal_ARM64_Release",
                outputPath: Arm64ApkPath,
                reportPath: Arm64ReportPath,
                scenes: enabledScenes,
                targetArch: AndroidArchitecture.ARM64,
                scriptingBackend: ScriptingImplementation.IL2CPP,
                developmentBuild: false,
                addBenchmarkDefine: false,
                overrideAppId: null);
        }

        [MenuItem("Tools/Benchmark/Build Emulator Benchmark APK")]
        public static void BuildEmulatorBenchmarkApk()
        {
            AndroidArchitecture arch = ResolveArchFromEnvOrArgs(AndroidArchitecture.X86_64);
            ScriptingImplementation backend = ResolveBackendFromEnvOrArgs(ScriptingImplementation.IL2CPP);
            bool devBuild = ResolveBoolEnv("MENAK_BENCHMARK_DEV", false);

            var scenes = PlayableScenesInOrder.Where(File.Exists).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[BENCH_BUILD_ERROR] None of the expected playable scenes were found.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            string baseAppId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            if (string.IsNullOrEmpty(baseAppId))
            {
                baseAppId = "com.DefaultCompany.MenakSopal";
            }
            string benchAppId = baseAppId.EndsWith(".bench", StringComparison.Ordinal) ? baseAppId : baseAppId + ".bench";

            BuildAndroidApk(
                buildName: "MenakSopal_Android_Benchmark",
                outputPath: BenchApkPath,
                reportPath: BenchReportPath,
                scenes: scenes,
                targetArch: arch,
                scriptingBackend: backend,
                developmentBuild: devBuild,
                addBenchmarkDefine: true,
                overrideAppId: benchAppId);
        }

        private static void BuildAndroidApk(
            string buildName,
            string outputPath,
            string reportPath,
            string[] scenes,
            AndroidArchitecture targetArch,
            ScriptingImplementation scriptingBackend,
            bool developmentBuild,
            bool addBenchmarkDefine,
            string overrideAppId)
        {
            Directory.CreateDirectory(OutputDir);

            // Snapshot original settings so ProjectSettings is restored cleanly in finally
            var origArch = PlayerSettings.Android.targetArchitectures;
            var origBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
            var origAppId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            var origDefines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
            var origDev = EditorUserBuildSettings.development;
            var origAppBundle = EditorUserBuildSettings.buildAppBundle;
            var origBuildTarget = EditorUserBuildSettings.activeBuildTarget;
            var origBuildTargetGroup = EditorUserBuildSettings.selectedBuildTargetGroup;

            BuildReport report = null;
            string appliedDefines = origDefines;
            bool succeeded = false;

            try
            {
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                {
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                }

                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.development = developmentBuild;
                PlayerSettings.Android.targetArchitectures = targetArch;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, scriptingBackend);

                if (!string.IsNullOrEmpty(overrideAppId))
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, overrideAppId);
                }

                var extraDefines = new List<string>();
                if (addBenchmarkDefine)
                {
                    extraDefines.Add(BenchmarkDefine);
                    if (!ContainsDefine(origDefines, BenchmarkDefine))
                    {
                        appliedDefines = string.IsNullOrWhiteSpace(origDefines)
                            ? BenchmarkDefine
                            : origDefines + ";" + BenchmarkDefine;
                        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, appliedDefines);
                    }
                }

                string effectiveAppId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = outputPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = developmentBuild ? BuildOptions.Development : BuildOptions.None,
                    extraScriptingDefines = extraDefines.ToArray()
                };

                Debug.Log($"[BENCH_BUILD_START] name={buildName} arch={targetArch} backend={scriptingBackend} dev={developmentBuild} appId={effectiveAppId} scenes={scenes.Length} out={outputPath}");
                report = BuildPipeline.BuildPlayer(options);
                succeeded = report != null && report.summary.result == BuildResult.Succeeded;

                var reportJson = BuildReportToJson(
                    buildName,
                    report,
                    outputPath,
                    effectiveAppId,
                    targetArch.ToString(),
                    scriptingBackend.ToString(),
                    developmentBuild,
                    string.Join(";", extraDefines),
                    scenes);

                File.WriteAllText(reportPath, JsonUtility.ToJson(reportJson, true));
                Debug.Log($"[BENCH_APK_BUILT] {JsonUtility.ToJson(reportJson, false)}");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                succeeded = false;
            }
            finally
            {
                // Restore every touched setting immediately so repo stays clean
                PlayerSettings.Android.targetArchitectures = origArch;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, origBackend);
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, origAppId);
                PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, origDefines);
                EditorUserBuildSettings.development = origDev;
                EditorUserBuildSettings.buildAppBundle = origAppBundle;
                if (origBuildTarget != BuildTarget.Android)
                {
                    EditorUserBuildSettings.SwitchActiveBuildTarget(origBuildTargetGroup, origBuildTarget);
                }
                AssetDatabase.SaveAssets();
            }

            if (Application.isBatchMode && !succeeded)
            {
                EditorApplication.Exit(1);
            }
        }

        private static AndroidBuildReportJson BuildReportToJson(
            string buildName,
            BuildReport report,
            string outputPath,
            string appId,
            string arch,
            string backend,
            bool devBuild,
            string extraDefines,
            string[] scenes)
        {
            long apkBytes = File.Exists(outputPath) ? new FileInfo(outputPath).Length : 0;
            var json = new AndroidBuildReportJson
            {
                buildName = buildName,
                timestampUtc = DateTime.UtcNow.ToString("o"),
                unityVersion = Application.unityVersion,
                result = report != null ? report.summary.result.ToString() : "NullReport",
                outputPath = outputPath,
                applicationIdentifier = appId,
                architecture = arch,
                scriptingBackend = backend,
                developmentBuild = devBuild,
                minSdkVersion = (int)PlayerSettings.Android.minSdkVersion,
                targetSdkVersion = (int)PlayerSettings.Android.targetSdkVersion,
                managedStrippingLevel = PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Android).ToString(),
                extraDefines = extraDefines,
                buildDurationSeconds = report != null ? Math.Round(report.summary.totalTime.TotalSeconds, 2) : 0,
                apkFileSizeBytes = apkBytes,
                apkFileSizeMB = Math.Round(apkBytes / (1024.0 * 1024.0), 2),
                reportTotalSizeBytes = report != null ? report.summary.totalSize : 0,
                reportTotalSizeMB = report != null ? Math.Round(report.summary.totalSize / (1024.0 * 1024.0), 2) : 0,
                totalErrors = report != null ? report.summary.totalErrors : -1,
                totalWarnings = report != null ? report.summary.totalWarnings : -1,
                scenes = scenes.ToList()
            };

            if (report == null) return json;

            // Categorize packed assets from BuildReport.packedAssets
            var packedBuckets = new Dictionary<string, (ulong bytes, int count)>(StringComparer.OrdinalIgnoreCase);
            var allEntries = new List<AssetSizeEntry>();

            foreach (var packed in report.packedAssets)
            {
                foreach (var info in packed.contents)
                {
                    string cat = CategorizePackedAsset(info.sourceAssetPath, info.type);
                    ulong sz = info.packedSize;
                    if (packedBuckets.TryGetValue(cat, out var existing))
                    {
                        packedBuckets[cat] = (existing.bytes + sz, existing.count + 1);
                    }
                    else
                    {
                        packedBuckets[cat] = (sz, 1);
                    }

                    if (sz > 0)
                    {
                        allEntries.Add(new AssetSizeEntry
                        {
                            path = info.sourceAssetPath,
                            category = cat,
                            bytes = sz,
                            sizeMB = Math.Round(sz / (1024.0 * 1024.0), 3)
                        });
                    }
                }
            }

            json.packedAssetsByCategory = packedBuckets
                .OrderByDescending(kv => kv.Value.bytes)
                .Select(kv => new CategorySize
                {
                    category = kv.Key,
                    bytes = kv.Value.bytes,
                    sizeMB = Math.Round(kv.Value.bytes / (1024.0 * 1024.0), 2),
                    count = kv.Value.count
                })
                .ToList();

            json.topLargestPackedAssets = allEntries
                .OrderByDescending(e => e.bytes)
                .Take(30)
                .ToList();

            // Categorize build output files
            var fileBuckets = new Dictionary<string, (ulong bytes, int count)>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in report.GetFiles())
            {
                string cat = CategorizeOutputFile(file.path);
                if (fileBuckets.TryGetValue(cat, out var existing))
                {
                    fileBuckets[cat] = (existing.bytes + file.size, existing.count + 1);
                }
                else
                {
                    fileBuckets[cat] = (file.size, 1);
                }
            }

            json.outputFilesByCategory = fileBuckets
                .OrderByDescending(kv => kv.Value.bytes)
                .Select(kv => new CategorySize
                {
                    category = kv.Key,
                    bytes = kv.Value.bytes,
                    sizeMB = Math.Round(kv.Value.bytes / (1024.0 * 1024.0), 2),
                    count = kv.Value.count
                })
                .ToList();

            return json;
        }

        private static string CategorizePackedAsset(string assetPath, Type assetType)
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return assetType != null ? assetType.Name : "Other";
            }

            if (assetPath.IndexOf("StreamingAssets", StringComparison.OrdinalIgnoreCase) >= 0)
                return "StreamingAssets";

            string ext = Path.GetExtension(assetPath).ToLowerInvariant();
            switch (ext)
            {
                case ".png":
                case ".jpg":
                case ".jpeg":
                case ".tga":
                case ".psd":
                case ".psb":
                case ".exr":
                case ".hdr":
                case ".bmp":
                case ".tif":
                case ".tiff":
                case ".spriteatlas":
                case ".spriteatlasv2":
                case ".rendertexture":
                    return "Textures";
                case ".wav":
                case ".mp3":
                case ".ogg":
                case ".aif":
                case ".aiff":
                case ".flac":
                case ".mixer":
                    return "Audio";
                case ".fbx":
                case ".obj":
                case ".dae":
                case ".3ds":
                case ".blend":
                case ".mesh":
                    return "Meshes";
                case ".anim":
                case ".controller":
                case ".overridecontroller":
                case ".playable":
                case ".mask":
                    return "Animations";
                case ".shader":
                case ".shadergraph":
                case ".shadersubgraph":
                case ".shadervariants":
                case ".compute":
                case ".cginc":
                case ".hlsl":
                    return "Shaders";
                case ".cs":
                case ".dll":
                case ".asmdef":
                    return "Scripts";
                case ".ttf":
                case ".otf":
                case ".fontsettings":
                    return "Fonts";
                case ".mat":
                    return "Materials";
                case ".prefab":
                case ".unity":
                    return "PrefabsAndScenes";
                default:
                    if (assetType != null)
                    {
                        string tn = assetType.Name;
                        if (tn.Contains("Texture") || tn.Contains("Sprite")) return "Textures";
                        if (tn.Contains("Audio")) return "Audio";
                        if (tn.Contains("Mesh")) return "Meshes";
                        if (tn.Contains("Animation") || tn.Contains("Animator")) return "Animations";
                        if (tn.Contains("Shader")) return "Shaders";
                        if (tn.Contains("MonoScript")) return "Scripts";
                        if (tn.Contains("Font")) return "Fonts";
                    }
                    return "Other";
            }
        }

        private static string CategorizeOutputFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return "Other";
            string lower = path.ToLowerInvariant();
            if (lower.Contains("streamingassets")) return "StreamingAssets";
            if (lower.EndsWith(".apk") || lower.EndsWith(".aab")) return "Package";
            if (lower.EndsWith(".so")) return "NativeLibraries";
            if (lower.EndsWith(".dex")) return "Dex";
            if (lower.EndsWith(".dll")) return "Scripts";
            if (lower.EndsWith(".assets") || lower.EndsWith(".ress") || lower.EndsWith(".resource")) return "PackedAssets";
            return "Other";
        }

        private static bool ContainsDefine(string defines, string target)
        {
            if (string.IsNullOrEmpty(defines)) return false;
            return defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Any(d => string.Equals(d.Trim(), target, StringComparison.Ordinal));
        }

        private static AndroidArchitecture ResolveArchFromEnvOrArgs(AndroidArchitecture fallback)
        {
            string val = Environment.GetEnvironmentVariable("MENAK_BENCHMARK_ARCH");
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-benchmarkArch", StringComparison.OrdinalIgnoreCase))
                {
                    val = args[i + 1];
                }
            }
            if (string.IsNullOrWhiteSpace(val)) return fallback;
            switch (val.Trim().ToUpperInvariant())
            {
                case "ARM64": return AndroidArchitecture.ARM64;
                case "X86_64":
                case "X8664": return AndroidArchitecture.X86_64;
                case "ARM64+X86_64":
                case "BOTH": return AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
                case "ARMV7": return AndroidArchitecture.ARMv7;
                default: return fallback;
            }
        }

        private static ScriptingImplementation ResolveBackendFromEnvOrArgs(ScriptingImplementation fallback)
        {
            string val = Environment.GetEnvironmentVariable("MENAK_BENCHMARK_BACKEND");
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-benchmarkBackend", StringComparison.OrdinalIgnoreCase))
                {
                    val = args[i + 1];
                }
            }
            if (string.IsNullOrWhiteSpace(val)) return fallback;
            switch (val.Trim().ToUpperInvariant())
            {
                case "MONO":
                case "MONO2X": return ScriptingImplementation.Mono2x;
                case "IL2CPP": return ScriptingImplementation.IL2CPP;
                default: return fallback;
            }
        }

        private static bool ResolveBoolEnv(string name, bool fallback)
        {
            string v = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrWhiteSpace(v)) return fallback;
            return v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
        }
    }
}
