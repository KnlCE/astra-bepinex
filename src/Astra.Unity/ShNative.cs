// SPDX-License-Identifier: MIT
#if IL2CPP
using System;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace Astra.Unity
{
    /// <summary>
    /// <see cref="Sh"/>'s two scene reads — light probes at a point, the scene's ambient probe — through
    /// the engine's own native calls, for an IL2CPP game whose build removed their managed side. Code
    /// stripping removes what the game's scripts never use from its metadata (MiSide, Unity 2021.3: no
    /// <c>SphericalHarmonicsL2</c>, no <c>LightProbes.GetInterpolatedProbe</c>, no
    /// <c>RenderSettings.ambientProbe</c>), but the Windows player (UnityPlayer.dll) is the same for every
    /// game and still registers those calls by name, so they are resolved here
    /// (<see cref="IL2CPP.ResolveICall{T}"/>) with the probe as a plain struct of the engine's layout,
    /// never the managed type. A call the player does not have resolves to a stand-in that throws
    /// "ICall … was not resolved" when used: <see cref="Compat.Stripped"/> counts it, and the caller
    /// goes without, as before.
    /// </summary>
    static unsafe class ShNative
    {
        /// <summary>The engine's <c>SphericalHarmonicsL2</c>: 27 floats, red's nine coefficients,
        /// then green's, then blue's.</summary>
        [StructLayout(LayoutKind.Sequential)]
        struct Probe
        {
            public fixed float C[27];

            public bool Zero
            {
                get
                {
                    for (int i = 0; i < 27; i++)
                        if (C[i] != 0f) return false;
                    return true;
                }
            }
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate IntPtr LightProbesD();

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int CountD(IntPtr probes);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void InterpolatedD(ref Vector3 position, IntPtr renderer, out Probe probe);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void AmbientD(out Probe probe);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void EvaluateD(ref Probe probe, IntPtr directions, IntPtr results);

        static LightProbesD lightProbes;
        static CountD count;
        static InterpolatedD interpolated;
        static AmbientD ambient;
        static EvaluateD evaluate;

        /// <summary>Light probes interpolated at <paramref name="at"/>, toward each of
        /// <paramref name="directions"/>; null where the scene has none, or where they read exactly zero
        /// (never baked) — as <see cref="Sh"/>'s.</summary>
        public static Color[] Local(Vector3 at, Vector3[] directions)
        {
            lightProbes ??= IL2CPP.ResolveICall<LightProbesD>("UnityEngine.LightmapSettings::get_lightProbes");
            count ??= IL2CPP.ResolveICall<CountD>("UnityEngine.LightProbes::get_count");
            interpolated ??= IL2CPP.ResolveICall<InterpolatedD>("UnityEngine.LightProbes::GetInterpolatedProbe_Injected");
            IntPtr probes = lightProbes();
            if (probes == IntPtr.Zero || count(probes) == 0) return null;
            interpolated(ref at, IntPtr.Zero, out var probe);
            return probe.Zero ? null : Evaluate(ref probe, directions);
        }

        /// <summary>The scene's own ambient probe (<c>RenderSettings.ambientProbe</c>).</summary>
        public static Color[] Global(Vector3[] directions)
        {
            ambient ??= IL2CPP.ResolveICall<AmbientD>("UnityEngine.RenderSettings::get_ambientProbe_Injected");
            ambient(out var probe);
            return Evaluate(ref probe, directions);
        }

        /// <summary>A probe's light on a surface facing each of <paramref name="directions"/>: the
        /// engine's own <c>SphericalHarmonicsL2.Evaluate</c>, so it reads what <see cref="Sh"/> would.</summary>
        static Color[] Evaluate(ref Probe probe, Vector3[] directions)
        {
            evaluate ??= IL2CPP.ResolveICall<EvaluateD>("UnityEngine.Rendering.SphericalHarmonicsL2::EvaluateInternal");
            var dirs = new Il2CppStructArray<Vector3>(directions.Length);
            var cols = new Il2CppStructArray<Color>(directions.Length);
            for (int i = 0; i < directions.Length; i++) dirs[i] = directions[i];
            evaluate(ref probe, dirs.Pointer, cols.Pointer);
            var result = new Color[directions.Length];
            for (int i = 0; i < result.Length; i++) result[i] = cols[i];
            return result;
        }
    }
}
#endif
