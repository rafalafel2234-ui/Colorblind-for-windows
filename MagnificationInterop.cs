using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace DaltonismoFilter
{
    internal static class MagnificationInterop
    {
        [DllImport("Magnification.dll", EntryPoint = "MagInitialize")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MagInitialize();

        [DllImport("Magnification.dll", EntryPoint = "MagUninitialize")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MagUninitialize();

        [StructLayout(LayoutKind.Sequential)]
        private struct MAGCOLOREFFECT
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 25)]
            public float[] transform;
        }

        [DllImport("Magnification.dll", EntryPoint = "MagSetFullscreenColorEffect")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MagSetFullscreenColorEffect(ref MAGCOLOREFFECT pEffect);

        private static MAGCOLOREFFECT _current;

        // Substitua ou complemente SetEffectMatrix com validação simples
        public static void SetEffectMatrix(float[] matrix25)
        {
            if (matrix25 == null || matrix25.Length != 25) throw new ArgumentException("Matriz deve conter 25 floats (5x5).", nameof(matrix25));
            // Clamp simples para evitar valores extremos que causem clipping grave
            float Clamp(float v) => MathF.Max(-1f, MathF.Min(2f, v));
            var clamped = matrix25.Select(Clamp).ToArray();
            _current = new MAGCOLOREFFECT { transform = clamped };
        }

        public static bool SetCurrentEffect()
        {
            if (_current.transform == null) return false;
            return MagSetFullscreenColorEffect(ref _current);
        }

        public static void SetNone()
        {
            float[] identity = new float[25];
            for (int i = 0; i < 5; i++) identity[i * 5 + i] = 1f;
            var ident = new MAGCOLOREFFECT { transform = identity };
            MagSetFullscreenColorEffect(ref ident);
        }
    }
}