# C Larp

C Larp is an experimental compiled language for terminal programs and system
tools. The compiler supports Windows x64 and Linux x86_64.

This repository contains the bootstrap compiler, written in C#/.NET, the
compiler terminal, and the tests. The native backends generate C Larp PE32+
programs on Windows and ELF64 on Linux; the produced programs do not use the
.NET runtime.

The executable bootstrap links the native modules into a single assembly to
form a portable, self-contained distribution on each system.

## Status

Blocks 1 through 8 implementation complete:

- compilable foundation, initial terminal and basic commands;
- official corpus with 51 C Larp programs;
- 22 accepted cases with expected results;
- 29 rejected cases covering all current phases;
- stable diagnostics catalog and structural validator;
- real lexer with tokens, values, spans, line, column and error recovery;
- lexical diagnostics `L0001` through `L0005`;
- inspection via `clarp emit tokens` and regression via `clarp corpus lex`;
- parser with typed AST, precedence and syntactic recovery;
- diagnostics `P1001` through `P1006` and safe fallback `P1099`;
- inspection via `clarp emit ast` and regression via `clarp corpus parse`;
- symbols, scopes, types and defined initialization;
- checking of returns, loops, modules and signatures;
- real `clarp check` command and `clarp corpus semantic` regression;
- typed IR with functions, slots, temporaries and basic blocks;
- lowering of conditionals, loops, short-circuit, calls and returns;
- structural and type checker for the IR;
- inspection via `clarp emit typed-ir` and regression via `clarp corpus ir`;
- own AMD64 instruction emitter and Windows x64 ABI;
- own PE32+ writer with imports, unwind and relocations;
- minimal native runtime for the seven `std.io` functions;
- PE structural checker and deterministic byte-for-byte emission;
- Linux x86_64 emitter with System V AMD64 ABI;
- own static ELF64 writer, without `clang`, `ld`, libc or dynamic loader;
- Linux runtime via syscalls, separate RX/R segments and non-executable stack;
- automatic selection of the native backend according to the host system;
- code generation via `clarp build` and regression via `clarp corpus backend`;
- integrated execution via `clarp run`, preserving streams and exit code;
- timeout, output limit and safe cleanup of temporaries;
- terminal with all seven required shortcuts active;
- end-to-end validation of the 51 official cases;
- portable, self-contained distributions for Windows x64, Linux x64 with glibc
  and Linux x64 with musl.

Current version: `C Larp Compiler 0.1.0-alpha.10`. The target shown by
`--version` is selected automatically between `windows-x64` and `linux-x64`.

Alpha 9 added a code editor to the terminal itself. Alpha 10 keeps that editor
and adds interactive input to compiled programs with `io::read_line()`,
`io::read_i32()` and `io::read_bool()`. Programs written for previous versions
remain compatible.

## Using the portable distribution

The final packages include the required runtime inside the executable itself;
there is no need to install .NET.

On Windows 10 or 11 x64, after extracting the ZIP:

```powershell
.\clarp.exe --version
.\clarp.exe
.\clarp.exe check .\examples\hello.clarp
.\clarp.exe build .\examples\hello.clarp -o .\hello.exe
.\hello.exe
.\clarp.exe run .\examples\hello.clarp
```

When running `clarp.exe` without arguments, use `new meu_programa.clarp` to
start a file inside the terminal. See `docs/QUICKSTART_ALPHA_10.md` or
`LEIA-ME.md` inside the package for the full tutorial.

On Linux x86_64, choose the `LINUX_X64` package for distributions with glibc
(including CachyOS, antiX, Arch, Debian, Ubuntu and Fedora) or
`LINUX_MUSL_X64` for distributions with musl, such as Alpine. After extracting
the `.tar.gz` archive:

```bash
./clarp --version
./clarp
./clarp check examples/hello.clarp
./clarp build examples/hello.clarp -o hello
./hello
./clarp run examples/hello.clarp
```

The package already registers `clarp` as executable. If the extraction tool
does not preserve the permission, run `chmod +x clarp`. The specific guide is
in `docs/QUICKSTART_LINUX_X64_ALPHA_10.md`.

Current Linux support is x86_64/AMD64. ARM64 and 32-bit Linux systems require
their own backends and packages.

## Alpha 10 interactive input

The `std.io` module has seven functions. The four output operations remain the
same, and the three new reads take no arguments:

```clarp
get str as nome = io::read_line();
get i32 as idade = io::read_i32();
get bool as continuar = io::read_bool();
```

Each call reads a line from `stdin`, with a 4096-byte limit. `read_line`
removes the terminator and returns an empty string on EOF. `read_i32` accepts
surrounding whitespace and a sign and returns `0` for invalid input or
overflow. `read_bool` accepts exactly lowercase `true` or `false`, with
surrounding whitespace, and returns `false` for any invalid input. See
`docs/INPUT_SPEC_ALPHA_10.md` and `examples/entrada.clarp`.

## Requirements to develop the bootstrap

- Windows x64 or Linux x86_64;
- .NET SDK 10.0.300;
- PowerShell 7/Windows PowerShell 5.1 for the `.ps1` scripts, or Bash for the
  Linux publishing script.

## Build

```powershell
dotnet build CLarp.slnx -c Release
```

## Test

```powershell
dotnet run --project tests/CLarp.SmokeTests -c Release
dotnet run --project tests/CLarp.LinuxBackendTests -c Release
dotnet run --project tests/CLarp.WindowsInputBackendTests -c Release
```

On Windows, the full interactive editor flow can be exercised in a real
pseudoterminal after the build:

```powershell
dotnet run --project tools/CLarp.TerminalHarness -c Release -- `
    src/CLarp.Cli/bin/Release/net10.0/clarp.exe --timeout 30
```

## Run

```powershell
dotnet run --project src/CLarp.Cli -- --version
dotnet run --project src/CLarp.Cli -- --help
dotnet run --project src/CLarp.Cli -- doctor
dotnet run --project src/CLarp.Cli -- corpus validate corpus
dotnet run --project src/CLarp.Cli -- corpus lex corpus
dotnet run --project src/CLarp.Cli -- corpus parse corpus
dotnet run --project src/CLarp.Cli -- corpus semantic corpus
dotnet run --project src/CLarp.Cli -- corpus ir corpus
dotnet run --project src/CLarp.Cli -- corpus backend corpus
dotnet run --project src/CLarp.Cli -- check examples/hello.clarp
dotnet run --project src/CLarp.Cli -- emit tokens examples/hello.clarp
dotnet run --project src/CLarp.Cli -- emit ast examples/hello.clarp
dotnet run --project src/CLarp.Cli -- emit typed-ir examples/hello.clarp
dotnet run --project src/CLarp.Cli -- build examples/hello.clarp -o hello
dotnet run --project src/CLarp.Cli -- run examples/hello.clarp
```

Without arguments, the executable opens the compiler's initial terminal.
Without `-o`, `build` uses `.exe` on Windows and no suffix on Linux.

## Validate the corpus

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-corpus.ps1
```

The command checks the manifest, files, encoding, paths, execution oracles and
diagnostics catalog coverage. It does not interpret or compile the programs.

## Validate the lexer

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-lexer.ps1
```

This command runs the lexer over the 51 programs and requires the five invalid
lexical cases to produce exactly the expected code and location.

## Validate the parser

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-parser.ps1
```

The parser is run over all cases that pass the lexer. The seven syntactic
rejections must produce exact code and location.

## Validate semantics

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-semantics.ps1
```

The 12 invalid lexer/parser cases stop before analysis. The 22 accepted
programs must pass, and 17 must produce exactly the expected semantic
diagnostic.

## Validate the typed IR

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-ir.ps1
```

The 22 accepted programs must produce verified, deterministic IR. The 29
rejected ones stop before lowering.

## Validate the native backend

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-backend.ps1
```

The 22 accepted programs must produce valid, deterministic PE32+. The backend
is run twice over each source and the bytes are compared. On Linux, the
`CLarp.LinuxBackendTests` suite requires static, deterministic AMD64 ELF64,
validates the System V ABI, segment permissions and runs the entire accepted
corpus on a CPU emulator.

To also start the programs on Windows:

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-native-runtime.ps1
```

A local Code Integrity policy may block unsigned executables. The script
separates that external block from a real divergence.

## Validate the end-to-end flow

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/validate-end-to-end.ps1
```

This script uses the public `run` command on the 51 programs, compares exactly
stdout, stderr and exit code, confirms the rejections and looks for leaked
temporaries. It also runs a source on a path with spaces and symbols and
confirms that a neighboring persistent `.exe` remains intact.

## Interactive terminal

Without arguments, `clarp` opens the terminal with two modes:

- **command mode**, used to choose actions and files;
- **edit mode**, used to write C Larp code inside the terminal itself.

The editor commands are:

| Command | Action |
|---|---|
| `new [arquivo.clarp]` | starts a buffer with a basic template and enters the editor |
| `open [arquivo.clarp]` | opens an existing file and enters the editor |
| `edit` | returns to the editor with the current buffer |
| `save [novo.clarp]` | saves in UTF-8 or chooses a new path |
| `close` | closes the current buffer, with protection if there are changes |
| `larpfetch [tema]` | shows logo/specs and changes the session colors |

The existing commands remain available: `check`, `build`, `run`, `status`,
`clear`, `help` and `quit`.

| Key | Action | Mode |
|---|---|---|
| `Ctrl+N` | new file | commands |
| `Ctrl+O` | open file | commands |
| `Ctrl+E` | enter or return to the editor | commands |
| `Ctrl+S` | save | both |
| `F6` | check the current buffer contents directly | both |
| `F7` | save and compile | both |
| `F5` | save, compile and run | both |
| `F8` or `Esc` | return to commands without losing the buffer | editor |
| `F1` | help | both |
| `Ctrl+L` | clear or redraw the screen | commands |
| `Ctrl+Q` | quit with change protection | both |

The editor keeps a single buffer and shows lines, cursor, current file and
change state. Operations that replace or close a changed buffer do not discard
it silently. If the file changes outside the compiler, the editor refuses to
overwrite; `save outro.clarp` preserves the buffer at a new path.

### Larpfetch and themes

`larpfetch` shows a hexagonal logo in characters and real information about
version, language, native target, system, architecture, logical CPU, runtime,
available library, terminal, document and current theme.

```text
larpfetch
larpfetch temas
larpfetch roxo
```

Themes available: `padrao`, `roxo`, `azul`, `verde`, `ambar`, `vermelho` and
`mono`. The change applies to the current C Larp session and does not modify
the terminal background or global configuration.

Alpha 10 does not yet have a debugger, autocomplete, multiple tabs or semantic
syntax highlighting.

## Publishing

The Alpha 10 scripts publish and package the Windows edition without replacing
Alpha 9 artifacts:

```powershell
powershell.exe -ExecutionPolicy Bypass -File scripts/publish-alpha-10.ps1
powershell.exe -ExecutionPolicy Bypass -File scripts/package-alpha-10.ps1
```

The publish generates a single self-contained `clarp.exe`; the package brings
together the executable, six examples, the corpus and the documentation. The
scripts `publish-alpha-9.ps1`, `package-alpha-9.ps1`,
`audit-package-alpha-9.ps1` and `release-alpha-9.ps1` remain in the repository
to reproduce and audit the previous edition.

The Block 8 scripts remain in the repository as historical record, but exact
reproduction of Alpha 8 depends on the original source tree; the already
audited Alpha 8 artifacts remain preserved in `outputs`.

For Linux, `scripts/publish-alpha-10-linux-x64.ps1` and
`scripts/package-alpha-10-linux-x64.ps1` generate the glibc or musl packages
from any machine with the .NET SDK:

```powershell
powershell.exe -ExecutionPolicy Bypass `
    -File scripts/publish-alpha-10-linux-x64.ps1
powershell.exe -ExecutionPolicy Bypass `
    -File scripts/package-alpha-10-linux-x64.ps1
```

C Larp executables generated on Linux are static ELF64 via syscalls and do not
depend on the distribution's libc.

## Architecture

```text
.clarp file
    -> lexer
    -> parser / AST
    -> resolution and types
    -> typed IR
    -> host target selection
       -> Windows x64 backend / Microsoft ABI -> PE/COFF executable
       -> Linux x86_64 backend / System V ABI -> static ELF64 executable
```

The approved contracts are in `docs/SCOPE_V0.1.md`. The specifications are in
`docs/LEXICAL_SPEC_V0.1.md`, `docs/SYNTAX_SPEC_V0.1.md` and
`docs/SEMANTIC_SPEC_V0.1.md`. The IR contract is in
`docs/TYPED_IR_SPEC_V0.1.md` and the backend in
`docs/NATIVE_BACKEND_SPEC_V0.1.md`. The runner and the terminal are in
`docs/EXECUTION_SPEC_V0.1.md`; the detailed input contract is in
`docs/INPUT_SPEC_ALPHA_10.md`. The corpus format is in `corpus/README.md`, the
errors in `docs/DIAGNOSTICS_V0.1.md` and the progress in `docs/STATUS.md`.
