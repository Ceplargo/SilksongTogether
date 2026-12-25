using System;
using System.Collections.Generic;
using BepInEx;
using Mono.Cecil;

namespace BossRule;

/// <summary>
/// Before BepInEx opens this session's log, the last session's goes into BepInEx\OldLogs. It patches nothing: BepInEx
/// takes a class for a patcher by TargetDLLs and Patch, and logs what Initialize throws.
/// </summary>
public static class LogKeeper {
    public static IEnumerable<string> TargetDLLs { get; } = Array.Empty<string>();

    public static void Patch(AssemblyDefinition assembly) {
    }

    public static void Initialize() => OldLogs.Keep(Paths.BepInExRootPath);
}
