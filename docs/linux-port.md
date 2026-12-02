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

## Desktop prototype

On Linux with .NET 10 SDK, C compiler and desktop dependencies, run:

```sh
dotnet run --project src/RtlTerminal.Desktop -c Release
```

This is a line-oriented shell preview using Avalonia and the Linux PTY helper. It supports command submission, Ctrl+C and basic line direction. It does not yet support direct terminal keystrokes, cell-accurate colors/cursor, dynamic resize, or Codex full-screen rendering. No installer is produced yet.

## Interactive renderer preview
The desktop now uses a custom drawing surface with ANSI styles, SmartRtl segments, keyboard input, bracketed paste and PTY resize. This is an experimental renderer, not full Codex compatibility. Remaining: visual regression tests, exact bidi cursor mapping across styles, wide glyph positioning, scrollback navigation, mouse reporting, IME validation and real Codex/SSH sessions. Build success alone does not validate these behaviors.

## Packaging and interaction validation
Ubuntu: build on the target Ubuntu version using bash packaging/linux/build-deb.sh. The CI package is experimental; installation and GUI launch on target releases remain unverified. Arch: from a clean committed checkout as a non-root user with base-devel and .NET 10 SDK, run bash packaging/arch/build-local.sh. The script packages the committed HEAD, not working-tree edits. Arch build has not yet been verified. Both packages bundle the .NET runtime. For real Codex and SSH validation, launch the desktop and run codex and ssh against an authorized test host; verify Persian shaping, prompt editing, resize, Ctrl+C and full-screen redraw. No real account or remote host was used by automated tests. Mouse reporting currently covers basic button and wheel events, not drag/motion modes. Cache bounds are not measured performance gains.
