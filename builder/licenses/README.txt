What is in the builder folder
=============================

IronBuilder.exe, recipe.json, probes.txt,    Tekken 4 Native Recomp, Apache License 2.0 (licencias/ of the package)
include/*.h and the headers without extension
engine.part                                  the engine without the code of the game: the same licences as the engine (licencias/ and
                                             PROVENANCE.md of the package)
include/ps2/*.hpp, bin/eerecomp.exe,         ps2-web-recomp with the patches of this project, MIT (ps2-web-recomp-LICENSE-MIT.txt).
bin/vurecomp.exe                             The two programs have inside the static C++ runtime of Microsoft Visual C++ 2022 (Distributable Code)
bin/clang.exe                                LLVM 23.1.4, Apache License 2.0 with LLVM exceptions (LLVM-LICENSE.txt, clang-THIRD-PARTY.txt)

There is nothing of the game here: no code, translated or not, and no data. No headers or libraries of Visual Studio or of the
Windows SDK either: the few declarations needed are written by this project (include/t4std.h).
