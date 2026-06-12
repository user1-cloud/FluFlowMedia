using FluFlowMedia.Models;
using FluFlowMedia.Services;
using FluFlowMedia.ViewModels;
using FluFlowMedia.Views.Controls;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.UI;

namespace FluFlowMedia.Pages;

public sealed partial class WorkflowEditorPage : Page
{
    public WorkflowEditorViewModel ViewModel { get; }
    private readonly Dictionary<string, Microsoft.UI.Xaml.Shapes.Path> _connectionPaths = new();

    private const double CanvasW = 4000;
    private const double CanvasH = 4000;
    private const double MinZoom = 0.15;
    private const double MaxZoom = 3.0;

    // Node dragging
    private bool _isDragging;
    private double _dragStartX, _dragStartY;
    private double _nodeStartX, _nodeStartY;
    private string? _draggingNodeId;

    // Connection dragging
    private bool _isConnecting;
    private NodePort? _connectionSourcePort;
    private Microsoft.UI.Xaml.Shapes.Path? _rubberBandPath;

    // Canvas panning
    private bool _isPanning;
    private double _panStartX, _panStartY;
    private double _panOrigX, _panOrigY;

    private readonly LocalizationService _loc;

    public WorkflowEditorPage()
    {
        var app = (App)Application.Current;
        ViewModel = app.GetService<WorkflowEditorViewModel>();
        _loc = app.GetService<LocalizationService>();
        InitializeComponent();

        ApplyLocalizedTexts();

        ViewModel.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(ViewModel.GeneratedCommand))
                CommandPreview.Text = ViewModel.GeneratedCommand;
            if (e.PropertyName == nameof(ViewModel.CanvasScale))
                ApplyZoom();
            if (e.PropertyName == nameof(ViewModel.IsExecuting) || e.PropertyName == nameof(ViewModel.ExecutionStatus) || e.PropertyName == nameof(ViewModel.ExecutionProgress))
                UpdateProgressUI();
            if (e.PropertyName == nameof(ViewModel.ActiveConnectionSourcePortId))
            {
                if (ViewModel.ActiveConnectionSourcePortId == null)
                    RemoveRubberBand();
            }
            if (e.PropertyName == nameof(ViewModel.PublishedNodeTypes))
                UpdatePublishedSectionVisibility();
            if (e.PropertyName == nameof(ViewModel.CustomNodeTypes))
                UpdateCustomSectionVisibility();
        };

        // Nodes via ItemsControl — position containers when added
        ViewModel.Nodes.CollectionChanged += OnNodesCollectionChanged;
        ViewModel.Connections.CollectionChanged += (s, e) => RebuildConnections();
        ViewModel.QuickParameters.CollectionChanged += OnQuickParamsChanged;
        Loaded += OnLoaded;
        Unloaded += OnPageUnloaded;

        CanvasViewport.SizeChanged += (s, e) =>
        {
            CanvasViewport.Clip = new RectangleGeometry
            {
                Rect = new Rect(0, 0, CanvasViewport.ActualWidth, CanvasViewport.ActualHeight)
            };
        };

        _loc.LanguageChanged += OnLanguageChanged;
        Unloaded += (s, e) => _loc.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged(string lang) => ApplyLocalizedTexts();

    private void ApplyLocalizedTexts()
    {
        NewButtonText.Text = _loc["WorkflowEditor_New.Text"];
        SaveButtonText.Text = _loc["WorkflowEditor_Save.Text"];
        CategoryInputsText.Text = _loc["WorkflowEditor_CategoryInputs.Text"];
        CategoryProcessingText.Text = _loc["WorkflowEditor_CategoryProcessing.Text"];
        CategoryOutputsText.Text = _loc["WorkflowEditor_CategoryOutputs.Text"];
        CategoryPublishedText.Text = _loc["WorkflowEditor_CategoryPublished.Text"];
        CategoryCustomText.Text = _loc["WorkflowEditor_CategoryCustom.Text"];
        CategoryExternalInterfaceText.Text = _loc["WorkflowEditor_CategoryExternalInterface.Text"];
        RunButtonText.Text = _loc["WorkflowEditor_Run.Text"];
        CommandPreviewLabel.Text = _loc["WorkflowEditor_CommandPreview.Text"];
        ToolTipService.SetToolTip(CopyCommandButton, _loc["WorkflowEditor_CopyCommand.ToolTipService.ToolTip"]);
        ToolTipService.SetToolTip(BtnZoomIn, _loc["WorkflowEditor_ZoomIn.ToolTipService.ToolTip"]);
        ToolTipService.SetToolTip(BtnZoomOut, _loc["WorkflowEditor_ZoomOut.ToolTipService.ToolTip"]);
        ToolTipService.SetToolTip(BtnResetZoom, _loc["WorkflowEditor_ResetZoom.ToolTipService.ToolTip"]);
        PublishNodeLabel.Text = _loc["WorkflowEditor_PublishAsNode.Text"];
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.RefreshPublishedNodesAsync();
        await ViewModel.RefreshCustomNodesAsync();
        UpdatePublishedSectionVisibility();
        UpdateCustomSectionVisibility();
        RebuildConnections();
        RebuildQuickParamsFlyout();
        CommandPreview.Text = ViewModel.GeneratedCommand;

        // Position nodes loaded from a profile
        PositionAllNodes();
    }

    // ──── Node container positioning ────

    private void OnNodesCollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add && e.NewItems != null)
        {
            foreach (WorkflowNode node in e.NewItems)
                SchedulePositionNode(node);
        }
    }

    private void SchedulePositionNode(WorkflowNode node)
    {
        if (TryPositionNode(node)) return;

        EventHandler<object>? handler = null;
        handler = (s, e) =>
        {
            if (TryPositionNode(node))
                LayoutUpdated -= handler;
        };
        LayoutUpdated += handler;
    }

    private bool TryPositionNode(WorkflowNode node)
    {
        var cp = NodeItemsControl.ContainerFromItem(node) as UIElement;
        if (cp == null) return false;
        Canvas.SetLeft(cp, node.CanvasX);
        Canvas.SetTop(cp, node.CanvasY);
        return true;
    }

    private void PositionAllNodes()
    {
        foreach (var node in ViewModel.Nodes)
            SchedulePositionNode(node);
    }

    // ──── Connections (code-behind — geometry depends on node layout) ────

    private void RebuildConnections()
    {
        // Remove old connection paths
        foreach (var path in _connectionPaths.Values)
            NodeCanvas.Children.Remove(path);
        _connectionPaths.Clear();

        // Wait for node layout to settle
        NodeCanvas.UpdateLayout();

        // Draw connections behind the ItemsControl (insert at index 0)
        foreach (var conn in ViewModel.Connections)
        {
            var path = CreateConnectionPath(conn);
            if (path != null)
            {
                NodeCanvas.Children.Insert(0, path);
                _connectionPaths[conn.Id] = path;
            }
        }
    }

    // ──── Visual tree helpers ────

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T t)
                yield return t;
            foreach (var descendant in FindVisualChildren<T>(child))
                yield return descendant;
        }
    }

    private static FrameworkElement? FindNodeControl(DependencyObject parent, string nodeId)
    {
        return FindVisualChildren<NodeControlHost>(parent)
            .FirstOrDefault(c => c.Node != null && c.Node.Id == nodeId);
    }

    private static Ellipse? FindPortEllipse(DependencyObject parent, string portId)
    {
        return FindVisualChildren<Ellipse>(parent)
            .FirstOrDefault(e => e.DataContext is NodePort p && p.Id == portId);
    }

    private Point? GetPortCenter(WorkflowNode node, string portId)
    {
        var control = FindNodeControl(NodeItemsControl, node.Id);
        if (control == null) return null;

        var ellipse = FindPortEllipse(control, portId);
        if (ellipse == null) return null;

        try
        {
            var transform = ellipse.TransformToVisual(NodeCanvas);
            return transform.TransformPoint(new Point(6, 6));
        }
        catch
        {
            return null;
        }
    }

    // ──── Connection path geometry ────

    private static Color GetPortDataTypeColor(PortDataType dataType)
        => Converters.PortDataTypeToColorConverter.GetColor(dataType);

    private Microsoft.UI.Xaml.Shapes.Path? CreateConnectionPath(NodeConnection conn)
    {
        var geometry = CreateConnectionGeometry(conn);
        if (geometry == null) return null;

        var sourceNode = ViewModel.Nodes.FirstOrDefault(n => n.Id == conn.SourceNodeId);
        var sourcePort = sourceNode?.OutputPorts.FirstOrDefault(p => p.Id == conn.SourcePortId)
            ?? sourceNode?.InputPorts.FirstOrDefault(p => p.Id == conn.SourcePortId);
        var color = sourcePort != null ? GetPortDataTypeColor(sourcePort.DataType) : Colors.Gray;

        return new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = geometry,
            Stroke = new SolidColorBrush(color),
            StrokeThickness = 2
        };
    }

    private PathGeometry? CreateConnectionGeometry(NodeConnection conn)
    {
        var sourceNode = ViewModel.Nodes.FirstOrDefault(n => n.Id == conn.SourceNodeId);
        var targetNode = ViewModel.Nodes.FirstOrDefault(n => n.Id == conn.TargetNodeId);
        if (sourceNode == null || targetNode == null) return null;

        var from = GetPortCenter(sourceNode, conn.SourcePortId);
        var to = GetPortCenter(targetNode, conn.TargetPortId);
        if (from == null || to == null) return null;

        return CreateBezierGeometry((from.Value.X, from.Value.Y), (to.Value.X, to.Value.Y));
    }

    private static PathGeometry CreateBezierGeometry((double x, double y) from, (double x, double y) to)
    {
        double cx = Math.Abs(to.x - from.x) * 0.5;
        cx = Math.Min(cx, 150);

        var figure = new PathFigure { StartPoint = new Point(from.x, from.y) };
        var bezier = new BezierSegment
        {
            Point1 = new Point(from.x + cx, from.y),
            Point2 = new Point(to.x - cx, to.y),
            Point3 = new Point(to.x, to.y)
        };
        figure.Segments.Add(bezier);

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    private void UpdateConnectionPaths()
    {
        foreach (var conn in ViewModel.Connections)
        {
            if (_connectionPaths.TryGetValue(conn.Id, out var path))
            {
                var geometry = CreateConnectionGeometry(conn);
                if (geometry != null)
                    path.Data = geometry;
            }
        }
    }

    // ──── Port detection ────

    private static bool TryGetPortFromElement(DependencyObject? element, out NodePort? port)
    {
        while (element != null)
        {
            if (element is Grid { DataContext: NodePort p })
            {
                port = p;
                return true;
            }
            element = VisualTreeHelper.GetParent(element);
        }
        port = null;
        return false;
    }

    private NodePort? FindPortAtPoint(Point point, PortDirection direction)
    {
        foreach (var node in ViewModel.Nodes)
        {
            var ports = direction == PortDirection.Output ? node.OutputPorts : node.InputPorts;
            foreach (var port in ports)
            {
                var center = GetPortCenter(node, port.Id);
                if (center != null &&
                    Math.Abs(point.X - center.Value.X) < 15 &&
                    Math.Abs(point.Y - center.Value.Y) < 15)
                    return port;
            }
        }
        return null;
    }

    // ──── Node drag helpers (ItemsControl aware) ────

    private WorkflowNode? FindNodeFromElement(DependencyObject? element)
    {
        while (element != null)
        {
            if (element is NodeControlHost host && host.Node != null)
                return host.Node;
            element = VisualTreeHelper.GetParent(element);
        }
        return null;
    }

    private void SetNodeCanvasPosition(WorkflowNode node, double x, double y)
    {
        var cp = NodeItemsControl.ContainerFromItem(node) as ContentPresenter;
        if (cp != null)
        {
            Canvas.SetLeft(cp, x);
            Canvas.SetTop(cp, y);
        }
        // Keep model in sync
        node.CanvasX = x;
        node.CanvasY = y;
    }

    // ──── Node drag handlers ────

    private void OnNodePointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var originalSource = e.OriginalSource as DependencyObject;

        // Check if clicking on a port (for connection)
        if (TryGetPortFromElement(originalSource, out var port) && port != null)
        {
            var node = FindNodeFromElement(originalSource);
            if (node == null) return;

            _isConnecting = true;
            _connectionSourcePort = port;
            ViewModel.StartConnectionCommand.Execute(port.Id);

            var portCenter = GetPortCenter(node, port.Id);
            if (portCenter != null)
            {
                var point = e.GetCurrentPoint(NodeCanvas);
                var rubberColor = GetPortDataTypeColor(port.DataType);
                rubberColor.A = 180;
                _rubberBandPath = new Microsoft.UI.Xaml.Shapes.Path
                {
                    Stroke = new SolidColorBrush(rubberColor),
                    StrokeThickness = 2,
                    StrokeDashArray = new DoubleCollection { 4, 2 }
                };
                _rubberBandPath.Data = CreateBezierGeometry(
                    (portCenter.Value.X, portCenter.Value.Y),
                    (point.Position.X, point.Position.Y));
                NodeCanvas.Children.Add(_rubberBandPath);
            }

            NodeCanvas.CapturePointer(e.Pointer);
            e.Handled = true;
            return;
        }

        // Find the node being clicked
        var clickedNode = FindNodeFromElement(originalSource);
        if (clickedNode == null) return;

        // Only left-click drags nodes
        var cp = NodeItemsControl.ContainerFromItem(clickedNode) as ContentPresenter;
        if (cp == null) return;

        var pt = e.GetCurrentPoint(cp);
        if (!pt.Properties.IsLeftButtonPressed)
        {
            e.Handled = false;
            return;
        }

        e.Handled = true;
        _isDragging = true;
        _draggingNodeId = clickedNode.Id;
        cp.CapturePointer(e.Pointer);
        var dragPoint = e.GetCurrentPoint(NodeCanvas);
        _dragStartX = dragPoint.Position.X;
        _dragStartY = dragPoint.Position.Y;
        _nodeStartX = clickedNode.CanvasX;
        _nodeStartY = clickedNode.CanvasY;
    }

    private void OnNodePointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging || _draggingNodeId == null) return;

        var point = e.GetCurrentPoint(NodeCanvas);
        var dx = point.Position.X - _dragStartX;
        var dy = point.Position.Y - _dragStartY;

        var node = ViewModel.Nodes.FirstOrDefault(n => n.Id == _draggingNodeId);
        if (node == null) return;

        double nodeW = node.Width;
        double nodeH = node.Height;
        var (cx, cy) = ClampNodePosition(_nodeStartX + dx, _nodeStartY + dy, nodeW, nodeH);

        ViewModel.MoveNodeCommand.Execute((_draggingNodeId, cx, cy));
        SetNodeCanvasPosition(node, cx, cy);
        UpdateConnectionPaths();
    }

    private void OnNodePointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_draggingNodeId != null)
        {
            var cp = NodeItemsControl.ContainerFromItem(
                ViewModel.Nodes.FirstOrDefault(n => n.Id == _draggingNodeId)) as ContentPresenter;
            if (cp != null)
                cp.ReleasePointerCapture(e.Pointer);
        }
        _isDragging = false;
        _draggingNodeId = null;
    }

    // ──── Canvas handlers (connection drag, pan, node drag) ────

    private void OnCanvasPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_isPanning)
        {
            HandlePanMove(e);
            return;
        }

        if (_isDragging)
        {
            OnNodePointerMoved(sender, e);
            return;
        }

        if (!_isConnecting || _connectionSourcePort == null || _rubberBandPath == null) return;

        var point = e.GetCurrentPoint(NodeCanvas);

        var sourceNode = ViewModel.Nodes.FirstOrDefault(n => n.Id == _connectionSourcePort.ParentNodeId);
        if (sourceNode == null) return;

        var sourceCenter = GetPortCenter(sourceNode, _connectionSourcePort.Id);
        if (sourceCenter == null) return;

        _rubberBandPath.Data = CreateBezierGeometry(
            (sourceCenter.Value.X, sourceCenter.Value.Y),
            (point.Position.X, point.Position.Y));
    }

    private void OnCanvasPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_isPanning)
        {
            _isPanning = false;
            NodeCanvas.ReleasePointerCapture(e.Pointer);
            return;
        }

        if (_isDragging)
        {
            OnNodePointerReleased(sender, e);
            return;
        }

        if (!_isConnecting) return;

        NodeCanvas.ReleasePointerCapture(e.Pointer);
        RemoveRubberBand();

        var point = e.GetCurrentPoint(NodeCanvas);
        var targetDir = _connectionSourcePort?.Direction == PortDirection.Output
            ? PortDirection.Input : PortDirection.Output;
        var targetPort = FindPortAtPoint(point.Position, targetDir);

        if (targetPort != null && targetPort.Id != _connectionSourcePort?.Id)
        {
            ViewModel.CompleteConnectionCommand.Execute(targetPort.Id);
        }
        else if (_connectionSourcePort != null)
        {
            ViewModel.RemoveConnectionsForPort(_connectionSourcePort.Id);
            ViewModel.CancelConnectionCommand.Execute(null);
        }

        _isConnecting = false;
        _connectionSourcePort = null;
        _rubberBandPath = null;
    }

    private void RemoveRubberBand()
    {
        if (_rubberBandPath != null)
        {
            NodeCanvas.Children.Remove(_rubberBandPath);
            _rubberBandPath = null;
        }
    }

    // ──── Progress ────

    private void UpdateProgressUI()
    {
        if (ViewModel.IsExecuting)
        {
            ProgressPanel.Visibility = Visibility.Visible;
            ProgressStatus.Text = ViewModel.ExecutionStatus;
            ProgressBar.Value = ViewModel.ExecutionProgress;
            BtnRun.IsEnabled = false;
        }
        else
        {
            ProgressPanel.Visibility = Visibility.Collapsed;
            BtnRun.IsEnabled = true;
        }
    }

    // ──── Navigation & events ────

    protected override async void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.RefreshPublishedNodesAsync();
        await ViewModel.RefreshCustomNodesAsync();
        UpdatePublishedSectionVisibility();
        UpdateCustomSectionVisibility();
        if (e.Parameter is WorkflowProfile profile)
            ViewModel.LoadProfile(profile);
    }

    private void OnCanvasDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        ViewModel.ClearSelectionCommand.Execute(null);
    }

    // ──── Zoom ────

    private void ApplyZoom()
    {
        CanvasTransform.ScaleX = ViewModel.CanvasScale;
        CanvasTransform.ScaleY = ViewModel.CanvasScale;
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e)
    {
        ZoomAt(ViewModel.CanvasScale * 1.2,
            CanvasViewport.ActualWidth / 2, CanvasViewport.ActualHeight / 2);
    }

    private void OnZoomOutClick(object sender, RoutedEventArgs e)
    {
        ZoomAt(ViewModel.CanvasScale / 1.2,
            CanvasViewport.ActualWidth / 2, CanvasViewport.ActualHeight / 2);
    }

    private void OnResetZoomClick(object sender, RoutedEventArgs e)
    {
        CanvasTransform.TranslateX = 0;
        CanvasTransform.TranslateY = 0;
        ViewModel.CanvasScale = 1.0;
        ApplyZoom();
    }

    private void OnCanvasWheel(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(CanvasViewport);
        double delta = point.Properties.MouseWheelDelta;
        double factor = delta > 0 ? 1.15 : 1.0 / 1.15;
        ZoomAt(ViewModel.CanvasScale * factor, point.Position.X, point.Position.Y);
        e.Handled = true;
    }

    private void ZoomAt(double newScale, double anchorX, double anchorY)
    {
        newScale = Math.Clamp(newScale, MinZoom, MaxZoom);
        double oldScale = ViewModel.CanvasScale;
        if (Math.Abs(newScale - oldScale) < 0.001) return;

        double oldTx = CanvasTransform.TranslateX;
        double oldTy = CanvasTransform.TranslateY;

        ViewModel.CanvasScale = newScale;
        ApplyZoom();

        double ratio = newScale / oldScale;
        CanvasTransform.TranslateX = anchorX - (anchorX - oldTx) * ratio;
        CanvasTransform.TranslateY = anchorY - (anchorY - oldTy) * ratio;
    }

    // ──── Canvas pan (middle / right mouse drag) ────

    private void OnCanvasPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var originalSource = e.OriginalSource as DependencyObject;

        // Check for node interaction first (port connection or node drag)
        var node = FindNodeFromElement(originalSource);
        if (node != null)
        {
            // Try port connection
            if (TryGetPortFromElement(originalSource, out var port) && port != null)
            {
                _isConnecting = true;
                _connectionSourcePort = port;
                ViewModel.StartConnectionCommand.Execute(port.Id);

                var portCenter = GetPortCenter(node, port.Id);
                if (portCenter != null)
                {
                    var point = e.GetCurrentPoint(NodeCanvas);
                    var rubberColor = GetPortDataTypeColor(port.DataType);
                    rubberColor.A = 180;
                    _rubberBandPath = new Microsoft.UI.Xaml.Shapes.Path
                    {
                        Stroke = new SolidColorBrush(rubberColor),
                        StrokeThickness = 2,
                        StrokeDashArray = new DoubleCollection { 4, 2 }
                    };
                    _rubberBandPath.Data = CreateBezierGeometry(
                        (portCenter.Value.X, portCenter.Value.Y),
                        (point.Position.X, point.Position.Y));
                    NodeCanvas.Children.Add(_rubberBandPath);
                }

                NodeCanvas.CapturePointer(e.Pointer);
                e.Handled = true;
                return;
            }

            // Node drag (left button only)
            var cp = NodeItemsControl.ContainerFromItem(node) as ContentPresenter;
            var pt = e.GetCurrentPoint(cp ?? (UIElement)originalSource);
            if (cp != null && pt.Properties.IsLeftButtonPressed)
            {
                e.Handled = true;
                _isDragging = true;
                _draggingNodeId = node.Id;
                cp.CapturePointer(e.Pointer);
                var dragPoint = e.GetCurrentPoint(NodeCanvas);
                _dragStartX = dragPoint.Position.X;
                _dragStartY = dragPoint.Position.Y;
                _nodeStartX = node.CanvasX;
                _nodeStartY = node.CanvasY;
                return;
            }
        }

        // Canvas pan (any button)
        var canvasPt = e.GetCurrentPoint(CanvasViewport);
        if (canvasPt.Properties.IsLeftButtonPressed || canvasPt.Properties.IsMiddleButtonPressed || canvasPt.Properties.IsRightButtonPressed)
        {
            _isPanning = true;
            _panStartX = canvasPt.Position.X;
            _panStartY = canvasPt.Position.Y;
            _panOrigX = CanvasTransform.TranslateX;
            _panOrigY = CanvasTransform.TranslateY;
            NodeCanvas.CapturePointer(e.Pointer);
            e.Handled = true;
        }
    }

    private void HandlePanMove(PointerRoutedEventArgs e)
    {
        if (!_isPanning) return;
        var pt = e.GetCurrentPoint(CanvasViewport);
        CanvasTransform.TranslateX = _panOrigX + (pt.Position.X - _panStartX);
        CanvasTransform.TranslateY = _panOrigY + (pt.Position.Y - _panStartY);
    }

    // ──── Node position clamp ────

    private static (double x, double y) ClampNodePosition(double x, double y, double nodeW, double nodeH)
    {
        x = Math.Clamp(x, 0, CanvasW - nodeW);
        y = Math.Clamp(y, 0, CanvasH - nodeH);
        return (x, y);
    }

    private async void OnExecuteClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.ExecuteWorkflowCommand.ExecuteAsync(null);
    }

    private void OnCopyCommandClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(ViewModel.GeneratedCommand))
        {
            var dp = new Windows.ApplicationModel.DataTransfer.DataPackage();
            dp.SetText(ViewModel.GeneratedCommand);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dp);
        }
    }

    private void OnNodeTemplateTapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is Border { DataContext: NodeTemplate template })
            ViewModel.AddNodeCommand.Execute(template.NodeType);
    }

    private void OnPaletteItemDragStarting(UIElement sender, DragStartingEventArgs e)
    {
        if (sender is Border { DataContext: NodeTemplate template })
        {
            e.Data.SetText(template.NodeType);
            e.Data.RequestedOperation = DataPackageOperation.Copy;
        }
    }

    private void OnCanvasDragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.Text))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.IsCaptionVisible = true;
            e.DragUIOverride.Caption = _loc["Drag_AddNode"];
        }
    }

    private async void OnCanvasDrop(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.Text))
        {
            var nodeType = await e.DataView.GetTextAsync();
            var point = e.GetPosition(NodeCanvas);
            await ViewModel.AddNodeAt(nodeType, point.X, point.Y);
        }
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.QuickParameters.CollectionChanged -= OnQuickParamsChanged;
    }

    private void OnQuickParamsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        RebuildQuickParamsFlyout();
    }

    // ──── Quick Parameters Dropdown ────

    private void UpdatePublishedSectionVisibility()
    {
        PublishedSection.Visibility = ViewModel.PublishedNodeTypes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        PublishedItemsControl.ItemsSource = ViewModel.PublishedNodeTypes;
    }

    private void UpdateCustomSectionVisibility()
    {
        CustomSection.Visibility = ViewModel.CustomNodeTypes.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        CustomItemsControl.ItemsSource = ViewModel.CustomNodeTypes;
    }

    private void OnPublishedHeaderClick(object sender, RoutedEventArgs e)
    {
        if (PublishedContent.Visibility == Visibility.Visible)
        {
            PublishedContent.Visibility = Visibility.Collapsed;
            PublishedChevron.Glyph = "";
        }
        else
        {
            PublishedContent.Visibility = Visibility.Visible;
            PublishedChevron.Glyph = "";
        }
    }

    private void OnCustomHeaderClick(object sender, RoutedEventArgs e)
    {
        if (CustomContent.Visibility == Visibility.Visible)
        {
            CustomContent.Visibility = Visibility.Collapsed;
            CustomChevron.Glyph = "";
        }
        else
        {
            CustomContent.Visibility = Visibility.Visible;
            CustomChevron.Glyph = "";
        }
    }

    private void OnCustomNodeRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not NodeTemplate template) return;

        var menu = new MenuFlyout();
        var editItem = new MenuFlyoutItem { Text = _loc["CustomNode_EditNode.Text"] };
        editItem.Click += async (_, _) =>
        {
            await ViewModel.EditCustomNodeCommand.ExecuteAsync(template.NodeType);
        };
        menu.Items.Add(editItem);

        var deleteItem = new MenuFlyoutItem { Text = _loc["CustomNode_DeleteNode.Text"] };
        deleteItem.Click += async (_, _) =>
        {
            await ViewModel.DeleteCustomNodeCommand.ExecuteAsync(template.NodeType);
        };
        menu.Items.Add(deleteItem);

        menu.ShowAt(fe, e.GetPosition(fe));
        e.Handled = true;
    }

    private void OnQuickParamsClick(object sender, RoutedEventArgs e)
    {
        BuildQuickParamsFlyout();
    }

    private void BuildQuickParamsFlyout()
    {
        var scrollViewer = new ScrollViewer
        {
            MaxHeight = 400,
            MinWidth = 280,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };

        var stackPanel = new StackPanel { Spacing = 4, Padding = new Thickness(8) };
        var app = (App)Application.Current;

        if (ViewModel.QuickParameters.Count == 0)
        {
            stackPanel.Children.Add(new TextBlock
            {
                Text = _loc["WorkflowEditor_NoQuickParams"],
                Margin = new Thickness(4, 4, 4, 4),
                Foreground = (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"],
                FontSize = 11
            });
        }
        else
        {
            foreach (var qp in ViewModel.QuickParameters)
            {
                var node = ViewModel.Nodes.FirstOrDefault(n => n.Id == qp.SourceNodeId);
                var nodeName = node?.DisplayName ?? "(deleted)";

                var section = new StackPanel { Spacing = 2 };

                var header = new TextBlock
                {
                    Text = $"{nodeName} → {qp.DisplayName}",
                    FontSize = 10,
                    Foreground = (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"]
                };
                section.Children.Add(header);

                var editorRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };

                if (qp.IsDropdown && qp.DropdownOptions != null)
                {
                    var combo = new ComboBox
                    {
                        FontSize = 12,
                        Width = 120,
                        ItemsSource = qp.DropdownOptions,
                        SelectedItem = qp.Value
                    };
                    combo.SelectionChanged += (s, e) =>
                    {
                        if (combo.SelectedItem is string val)
                            app.GetService<WorkflowEditorViewModel>().SyncQuickParameterValue(qp.Id, val);
                    };
                    editorRow.Children.Add(combo);
                }
                else
                {
                    var tb = new TextBox
                    {
                        FontSize = 12,
                        Width = 120,
                        Text = qp.Value
                    };
                    tb.TextChanged += (s, e) =>
                    {
                        app.GetService<WorkflowEditorViewModel>().SyncQuickParameterValue(qp.Id, tb.Text);
                    };
                    editorRow.Children.Add(tb);
                }

                var removeBtn = new Button
                {
                    Padding = new Thickness(4),
                    Width = 24,
                    Height = 24,
                    Background = null,
                    BorderThickness = new Thickness(0),
                    Tag = qp.Id,
                    Content = new FontIcon { FontSize = 10, Glyph = "" }
                };
                removeBtn.Click += OnQuickParamRemoveClick;
                editorRow.Children.Add(removeBtn);

                section.Children.Add(editorRow);
                stackPanel.Children.Add(section);
            }
        }

        scrollViewer.Content = stackPanel;
        QuickParamsFlyout.Content = scrollViewer;
    }

    private void RebuildQuickParamsFlyout()
    {
        BuildQuickParamsFlyout();
    }

    private void OnQuickParamRemoveClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string paramId)
            ViewModel.RemoveQuickParameterCommand.Execute(paramId);
    }
}
