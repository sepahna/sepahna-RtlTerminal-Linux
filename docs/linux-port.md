# Linux port — development preview

Target: Ubuntu and Arch Linux (x86_64 first). GPL-3.0 and upstream copyright remain intact. The original Windows project is retained; main is not modified.

Phase 1: link the original terminal buffer, reflow and SmartRtl implementation into a portable .NET 10 library. Validate with the upstream buffer regression suite on Linux.

Next: define a session abstraction, implement native Linux PTY with resize, UTF-8 streaming, child lifecycle and terminal responses; implement Avalonia rendering and keyboard input, including contextual shaping and visual-to-logical cursor mapping. Test Codex, SSH, Bash and full-screen TUI behavior before packaging.

Local validation (requires .NET 10 SDK):
```sh
dotnet build src/RtlTerminal.Core -c Release
dotnet run --project tests/RtlTerminal.BufferTests -c Release
```

This branch is not yet a runnable Linux terminal. No Linux release or package has been produced.
