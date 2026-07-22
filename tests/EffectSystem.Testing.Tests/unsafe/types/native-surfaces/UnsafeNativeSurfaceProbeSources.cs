namespace EffectSystem.Testing.Tests.Unsafe.Types.NativeSurfaces;

/// <summary>ネイティブ API 終端規則の検査用ソース</summary>
internal static class UnsafeTerminationProbeSources
{
    /// <summary>NativeLibrary surface の発火 source</summary>
    internal const string NativeLibrarySurface =
        """
        using System;
        using System.Reflection;
        using System.Runtime.InteropServices;

        namespace Probe.Application;

        internal static class NativeLibraryProbe
        {
            private delegate IntPtr LoadWithAssembly(
                string libraryName,
                Assembly assembly,
                DllImportSearchPath? searchPath);
            private delegate bool TryLoad(
                string libraryName,
                out IntPtr handle);
            private delegate bool TryLoadWithAssembly(
                string libraryName,
                Assembly assembly,
                DllImportSearchPath? searchPath,
                out IntPtr handle);
            private delegate bool TryGetExport(
                IntPtr handle,
                string name,
                out IntPtr address);

            internal static void Use(Assembly assembly)
            {
                var handle = NativeLibrary.Load("probe");
                _ = NativeLibrary.Load("probe", assembly, null);
                _ = NativeLibrary.TryLoad("probe", out handle);
                _ = NativeLibrary.TryLoad("probe", assembly, null, out handle);
                _ = NativeLibrary.GetExport(handle, "entry");
                _ = NativeLibrary.TryGetExport(handle, "entry", out _);
                _ = NativeLibrary.GetMainProgramHandle();
                NativeLibrary.SetDllImportResolver(assembly, (_, _, _) => IntPtr.Zero);
                NativeLibrary.Free(handle);

                _ = new Func<string, IntPtr>(NativeLibrary.Load);
                _ = new LoadWithAssembly(NativeLibrary.Load);
                _ = new TryLoad(NativeLibrary.TryLoad);
                _ = new TryLoadWithAssembly(NativeLibrary.TryLoad);
                _ = new Func<IntPtr, string, IntPtr>(NativeLibrary.GetExport);
                _ = new TryGetExport(NativeLibrary.TryGetExport);
                _ = new Func<IntPtr>(NativeLibrary.GetMainProgramHandle);
                _ = new Action<Assembly, DllImportResolver>(NativeLibrary.SetDllImportResolver);
                _ = new Action<IntPtr>(NativeLibrary.Free);
            }
        }
        """;

    /// <summary>NativeMemory surface の発火 source</summary>
    internal const string NativeMemorySurface =
        """
        using System;
        using System.Runtime.InteropServices;

        namespace Probe.Application;

        internal static unsafe class NativeMemoryProbe
        {
            private delegate void* Allocate(nuint byteCount);
            private delegate void* AllocateElements(nuint elementCount, nuint elementSize);
            private delegate void* Reallocate(void* pointer, nuint byteCount);
            private delegate void* AlignedReallocate(
                void* pointer,
                nuint byteCount,
                nuint alignment);
            private delegate void Clear(void* pointer, nuint byteCount);
            private delegate void Copy(void* source, void* destination, nuint byteCount);
            private delegate void Fill(void* pointer, nuint byteCount, byte value);
            private delegate void Free(void* pointer);

            internal static void Use()
            {
                var pointer = NativeMemory.Alloc(1);
                _ = NativeMemory.Alloc(1, 1);
                _ = NativeMemory.AllocZeroed(1);
                _ = NativeMemory.AllocZeroed(1, 1);
                _ = NativeMemory.AlignedAlloc(1, 1);
                _ = NativeMemory.AlignedRealloc(pointer, 1, 1);
                _ = NativeMemory.Realloc(pointer, 1);
                NativeMemory.Clear(pointer, 1);
                NativeMemory.Copy(pointer, pointer, 1);
                NativeMemory.Fill(pointer, 1, 0);
                NativeMemory.AlignedFree(pointer);
                NativeMemory.Free(pointer);

                _ = new Allocate(NativeMemory.Alloc);
                _ = new AllocateElements(NativeMemory.Alloc);
                _ = new Allocate(NativeMemory.AllocZeroed);
                _ = new AllocateElements(NativeMemory.AllocZeroed);
                _ = new AllocateElements(NativeMemory.AlignedAlloc);
                _ = new AlignedReallocate(NativeMemory.AlignedRealloc);
                _ = new Reallocate(NativeMemory.Realloc);
                _ = new Clear(NativeMemory.Clear);
                _ = new Copy(NativeMemory.Copy);
                _ = new Fill(NativeMemory.Fill);
                _ = new Free(NativeMemory.AlignedFree);
                _ = new Free(NativeMemory.Free);
            }
        }
        """;

    /// <summary>AssemblyLoadContext unmanaged load の発火 source</summary>
    internal const string AssemblyLoadContextUnmanagedLoad =
        """
        using System;
        using System.Runtime.Loader;

        namespace Probe.Application;

        internal sealed class NativeLoader : AssemblyLoadContext
        {
            internal IntPtr Load(string path) => LoadUnmanagedDllFromPath(path);
            internal IntPtr Resolve(string name) => LoadUnmanagedDll(name);

            internal Func<string, IntPtr> Capture() => LoadUnmanagedDllFromPath;
            internal Func<string, IntPtr> CaptureResolver() => LoadUnmanagedDll;
        }
        """;
}
