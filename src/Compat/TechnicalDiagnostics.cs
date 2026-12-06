using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace NewGameMode
{
    // Turns a technical error into a conservative attribution:
    // only a stack frame that clearly belongs to another BaseMod is called a
    // mod conflict. Everything else is reported as this mod's own problem.
    public static class TechnicalDiagnostics
    {
        public static TechnicalErrorRecord Capture(Exception ex, string source)
        {
            TechnicalErrorRecord record = new TechnicalErrorRecord
            {
                present = true,
                classification = "self",
                exceptionType = ex == null ? "unknown" : ex.GetType().Name,
                message = ex == null ? "unknown" : (ex.Message ?? ""),
                primaryMod = null,
                mods = new string[0],
                frames = new string[0],
                url = CompatRuntime.SelfSurveyUrl,
                packedLog = null,
                timeUtc = DateTime.UtcNow.ToString("o")
            };
            try
            {
                List<string> frames = new List<string>();
                List<string> mods = new List<string>();
                string primary = null;
                if (ex != null)
                {
                    StackTrace trace = new StackTrace(ex, true);
                    for (int i = 0; i < trace.FrameCount && frames.Count < 12; i++)
                    {
                        StackFrame frame = trace.GetFrame(i);
                        MethodBase method = frame == null ? null : frame.GetMethod();
                        if (method == null) continue;
                        string folder;
                        string kind = Classify(method, out folder);
                        string label = (method.DeclaringType == null ? "?" : method.DeclaringType.FullName) + "." + method.Name +
                            " [" + kind + (string.IsNullOrEmpty(folder) ? "" : ":" + folder) + "]";
                        frames.Add(label);
                        if (kind == "other" && !string.IsNullOrEmpty(folder))
                        {
                            if (primary == null) primary = folder;
                            if (!mods.Contains(folder)) mods.Add(folder);
                        }
                    }
                }
                if (primary != null)
                {
                    record.classification = "conflict";
                    record.primaryMod = primary;
                    record.mods = mods.ToArray();
                    record.url = CompatRuntime.ConflictSurveyUrl;
                }
                record.frames = frames.ToArray();
                Harmony_Patch.LogError("[LobotomyRougeLike] COMPAT technical source=" + (source ?? "unknown") +
                    " class=" + record.classification + " primary=" + (record.primaryMod ?? "none") +
                    " exception=" + record.exceptionType + " message=" + record.message);
                try { S1Flow.Trigger("compat.technical", "class=" + record.classification + " primary=" + (record.primaryMod ?? "none") + " exception=" + record.exceptionType); } catch { }
            }
            catch (Exception diagnosticsError)
            {
                try { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT diagnostics failed " + diagnosticsError.GetType().Name); } catch { }
            }
            try { CompatRuntime.RecordTechnicalError(record); }
            catch (Exception recordError) { try { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT record failed " + recordError.GetType().Name); } catch { } }
            return record;
        }

        static string Classify(MethodBase method, out string folder)
        {
            folder = null;
            if (method == null) return "unknown";
            try
            {
                Assembly assembly = method.DeclaringType == null ? method.Module.Assembly : method.DeclaringType.Assembly;
                if (assembly == null) return "unknown";
                if (assembly == typeof(CompatRuntime).Assembly) return "self";
                string location = assembly.Location;
                if (CompatModInventory.IsSelfLocation(location)) return "self";
                folder = CompatModInventory.FolderForLocation(location);
                if (!string.IsNullOrEmpty(folder)) return "other";
                if (!string.IsNullOrEmpty(location) && location.IndexOf("\\Managed\\", StringComparison.OrdinalIgnoreCase) >= 0) return "vanilla";
                string name = assembly.GetName().Name ?? "";
                if (name == "Assembly-CSharp" || name == "Assembly-CSharp-firstpass" ||
                    name == "0Harmony" || name == "LobotomyBaseModLib" || name == "mscorlib" ||
                    name.StartsWith("System", StringComparison.Ordinal) || name.StartsWith("UnityEngine", StringComparison.Ordinal))
                    return "vanilla";
                folder = CompatModInventory.FolderForAssemblyName(name);
                if (!string.IsNullOrEmpty(folder)) return "other";
            }
            catch { }
            return "unknown";
        }
    }
}
