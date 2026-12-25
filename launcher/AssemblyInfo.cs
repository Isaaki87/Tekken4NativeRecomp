// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// Version information shown by Windows (file properties) and by analysis services: who makes the program,
// what it is and under which licence.
using System.Reflection;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("Tekken 4 Native Recomp launcher")]
[assembly: AssemblyDescription("Checks the user's own Tekken 4 disc image and starts the Tekken 4 Native Recomp engine")]
[assembly: AssemblyCompany("Tekken 4 Native Recomp contributors")]
[assembly: AssemblyProduct("Tekken 4 Native Recomp")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Tekken 4 Native Recomp contributors. Apache-2.0. https://github.com/Isaaki87/Tekken4NativeRecomp")]
[assembly: AssemblyVersion("0.3.0.0")]
[assembly: AssemblyFileVersion("0.3.0.0")]
[assembly: AssemblyInformationalVersion("0.3.0")]
[assembly: ComVisible(false)]
// Without it Windows Presentation Foundation behaves as in 4.0: no scaling of its own on each monitor.
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
