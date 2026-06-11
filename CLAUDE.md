# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build & Run

```bash
dotnet build                          # Debug build (default RID: win-x64)
dotnet run                            # Build & launch the WinUI 3 app
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

For MSI packaging (requires WiX Toolset installed):
```bash
cd Installer && build.bat             # Publishes → harvests → compiles → links MSI
```

## Architecture

WinUI 3 desktop app (.NET 10, Windows App SDK 2.1.3) following **MVVM** with `CommunityToolkit.Mvvm` source generators (`[ObservableProperty]`, `[RelayCommand]`) and DI via `Microsoft.Extensions.DependencyInjection`.

### Key concepts

- **Workflow Graph**: A visual DAG — nodes (`WorkflowNode`) connected by ports (`NodePort`) via `NodeConnection`. Nodes have `Category` (Input / Processing / Output), `NodeType` (e.g. `file_input`, `scale`, `file_output`), and a `Parameters` dictionary.
- **Profiles**: `WorkflowProfile` wraps a `WorkflowGraph` with name/description/timestamps, persisted as JSON in `%LocalAppData%\FluFlowMedia\Profiles\*.json`.
- **FFmpeg integration**: Auto-detects ffmpeg on PATH or common locations; can download from gyan.dev. The `FfmpegCommandBuilder` traverses the graph to emit the full `ffmpeg` CLI command (simple `-vf`/`-af` for linear chains, `-filter_complex` for multi-input/output).
- **Settings**: `AppSettings` stored as JSON at `%LocalAppData%\FluFlowMedia\settings.json` — theme mode, background material (Mica/MicaAlt/Acrylic/Solid), accent color, corner radius, navigation display mode, ffmpeg path, output directory.

### Project structure

```
Models/           # Domain types — WorkflowNode, WorkflowGraph, NodePort, etc.
ViewModels/       # MVVM ViewModels — includes NodeTemplateCatalog (all available node types)
Services/         # DI-registered services (all singleton)
  ThemeService    # Backdrop (Mica/Acrylic), ElementTheme, accent color runtime swap
  FfmpegService   # FFmpeg detection, download, version query
  FfmpegCommandBuilder  # WorkflowGraph → ffmpeg CLI string
  WorkflowProfileService  # JSON file CRUD + import/export via FilePicker
  WorkflowExecutionService  # Process.Run ffmpeg, parses `-progress pipe:1` output
Pages/            # XAML Pages — HomePage, SettingsPage, WorkflowEditorPage, AboutPage
Views/Controls/   # WorkflowNodeControl — UserControl renders a node with ports & param inputs
Converters/       # XAML IValueConverter implementations
Installer/        # WiX Toolset MSI build script
```

### DI wiring

All registrations in `App.ConfigureServices()`. Services are singletons; ViewModels are transient (except `WorkflowEditorViewModel` which is singleton to survive navigation). Pages resolve their VM from `App.GetService<T>()` in the constructor.

### Canvas / WorkflowEditorPage

The workflow editor uses an absolute-position Canvas. Nodes are `WorkflowNodeControl` UserControls positioned via `Canvas.SetLeft/SetTop`. Connections are `Path` elements with cubic Bézier curves, drawn as `PathGeometry` children on the Canvas, recalculated on `RebuildCanvas()`. Drag-and-drop from the node palette (left panel) uses WinRT `DataTransfer` API. Port connection is done via pointer capture on port ellipses.

### Theme system

`ThemeService` applies changes immediately (no restart needed):
- `ElementTheme` is set on the root `FrameworkElement` (not on `Application`)
- `SystemBackdrop` is set on the `Window` (MicaBackdrop / DesktopAcrylicBackdrop / null)
- Accent color overrides `SystemAccentColor*` resource keys in `Application.Resources`
- `CornerRadius` and `NavDisplayMode` changes use a debounce timer (300ms) before persisting
