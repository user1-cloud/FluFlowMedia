using FluFlowMedia.Models;
using FluFlowMedia.Services;
using FluFlowMedia.ViewModels;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace FluFlowMedia.Views.Controls;

public sealed partial class SubGraphNodeControl : UserControl
{
    public static readonly DependencyProperty NodeProperty =
        DependencyProperty.Register(nameof(Node), typeof(WorkflowNode), typeof(SubGraphNodeControl),
            new PropertyMetadata(null, OnNodeChanged));

    public WorkflowNode? Node
    {
        get => (WorkflowNode?)GetValue(NodeProperty);
        set => SetValue(NodeProperty, value);
    }

    private bool _isExpanded;
    private readonly LocalizationService _loc;

    public SubGraphNodeControl()
    {
        InitializeComponent();
        _loc = ((App)Application.Current).GetService<LocalizationService>();
    }

    private static void OnNodeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SubGraphNodeControl c && e.NewValue is WorkflowNode node)
        {
            c.BuildParameters(node);
            c.RebuildSubGraph();
        }
    }

    private void OnToggleClick(object sender, RoutedEventArgs e)
    {
        _isExpanded = !_isExpanded;
        SubGraphPanel.Visibility = _isExpanded ? Visibility.Visible : Visibility.Collapsed;
        ToggleIcon.Glyph = _isExpanded ? "" : "";

        if (_isExpanded)
        {
            Width = 520;
            if (Node?.SubGraph != null)
                RebuildSubGraph();
        }
        else
        {
            Width = 260;
        }

        UpdateLayout();
        if (Node != null)
            Node.Height = _isExpanded ? ActualHeight : 120;
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (Node == null) return;
        var app = (App)Application.Current;
        var vm = app.GetService<WorkflowEditorViewModel>();
        vm.RemoveNodeCommand.Execute(Node.Id);
    }

    // ──── Mini workflow canvas rendering (ComfyUI-style) ────

    private const double HeaderH = 24;
    private const double PortRowH = 20;
    private const double ParamRowH = 16;
    private const double DotSize = 10;
    private const double DotHalf = 5;
    private const double DotInset = 3;   // dot center distance from card edge
    private const double LayerGapX = 28;
    private const double NodeGapY = 12;
    private const double CanvasPad = 10;
    private const double MinCardW = 140;

    // Per-node data needed for drawing connections
    private sealed record MiniNodeLayout(
        double X, double Y, double W, double H,
        int PortCount, int ParamCount,
        List<(string name, Windows.UI.Color color)> Inputs,
        List<(string name, Windows.UI.Color color)> Outputs);

    private void RebuildSubGraph()
    {
        SubGraphCanvas.Children.Clear();
        if (Node?.SubGraph == null) return;

        var sg = Node.SubGraph;
        var nodes = sg.Nodes.Where(n => n.Category != NodeCategory.ExternalInterface).ToList();
        if (nodes.Count == 0) return;

        var nodeDict = nodes.ToDictionary(n => n.Id);

        // ── topological layering ──
        var inDegree = nodes.ToDictionary(n => n.Id, _ => 0);
        var outgoing = nodes.ToDictionary(n => n.Id, _ => new List<string>());
        foreach (var conn in sg.Connections)
        {
            if (!nodeDict.ContainsKey(conn.SourceNodeId) || !nodeDict.ContainsKey(conn.TargetNodeId))
                continue;
            outgoing[conn.SourceNodeId].Add(conn.TargetNodeId);
            inDegree[conn.TargetNodeId]++;
        }

        var layer = new Dictionary<string, int>();
        var queue = new Queue<string>();
        foreach (var n in nodes)
            if (inDegree[n.Id] == 0) { layer[n.Id] = 0; queue.Enqueue(n.Id); }
        if (queue.Count == 0) { layer[nodes[0].Id] = 0; queue.Enqueue(nodes[0].Id); }

        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            int nextL = layer[id] + 1;
            foreach (var tgt in outgoing[id])
            {
                int cur = layer.GetValueOrDefault(tgt, int.MinValue);
                if (cur < nextL) { layer[tgt] = nextL; queue.Enqueue(tgt); }
            }
        }
        foreach (var n in nodes)
            if (!layer.ContainsKey(n.Id)) layer[n.Id] = 0;

        var layerGroups = nodes.GroupBy(n => layer[n.Id]).OrderBy(g => g.Key).ToList();

        // ── calculate card dimensions (using exact positioning) ──
        var layouts = new Dictionary<string, MiniNodeLayout>();

        // Helper: estimate text pixel width
        static double TextW(string s, double fontSize) => s.Length * (fontSize * 0.58);

        foreach (var n in nodes)
        {
            var inputs = n.InputPorts.Select(p =>
                (p.Name, Converters.PortDataTypeToColorConverter.GetColor(p.DataType))).ToList();
            var outputs = n.OutputPorts.Select(p =>
                (p.Name, Converters.PortDataTypeToColorConverter.GetColor(p.DataType))).ToList();
            var visParams = n.Parameters.Where(kvp => !kvp.Key.StartsWith("_")).Take(5).ToList();

            int portRows = Math.Max(1, Math.Max(inputs.Count, outputs.Count));
            int paramRows = visParams.Count;

            // Compute card width from content
            double maxInW = 0, maxOutW = 0;
            foreach (var (name, _) in inputs) maxInW = Math.Max(maxInW, TextW(name, 10));
            foreach (var (name, _) in outputs) maxOutW = Math.Max(maxOutW, TextW(name, 10));

            double maxParamW = 0;
            foreach (var kvp in visParams)
                maxParamW = Math.Max(maxParamW, TextW($"{kvp.Key}: {kvp.Value}", 9));

            double contentW = DotInset + DotSize + 4 + maxInW + 12 + maxOutW + 4 + DotSize + DotInset;
            double cardW = Math.Max(MinCardW, Math.Max(contentW, maxParamW + 24));
            double cardH = HeaderH + portRows * PortRowH + paramRows * ParamRowH + 4;

            layouts[n.Id] = new MiniNodeLayout(0, 0, cardW, cardH, portRows, paramRows, inputs, outputs);
        }

        // ── assign positions ──
        double colX = CanvasPad;
        foreach (var lg in layerGroups)
        {
            double y = CanvasPad;
            double layerMaxW = lg.Max(n => layouts[n.Id].W);
            foreach (var n in lg)
            {
                var lo = layouts[n.Id];
                layouts[n.Id] = lo with { X = colX, Y = y };
                y += lo.H + NodeGapY;
            }
            colX += layerMaxW + LayerGapX;
        }

        // ── draw connections (using exact dot positions) ──
        foreach (var conn in sg.Connections)
        {
            if (!nodeDict.TryGetValue(conn.SourceNodeId, out var srcNode)) continue;
            if (!nodeDict.TryGetValue(conn.TargetNodeId, out var tgtNode)) continue;

            var srcPortIdx = srcNode.OutputPorts.ToList().FindIndex(p => p.Id == conn.SourcePortId);
            if (srcPortIdx < 0)
            {
                srcPortIdx = srcNode.InputPorts.ToList().FindIndex(p => p.Id == conn.SourcePortId);
                if (srcPortIdx < 0) continue;
            }
            var tgtPortIdx  = tgtNode.InputPorts.ToList().FindIndex(p => p.Id == conn.TargetPortId);
            if (tgtPortIdx < 0) continue;

            var srcLo = layouts[conn.SourceNodeId];
            var tgtLo = layouts[conn.TargetNodeId];

            // Output dot center (right edge of source card)
            double srcX = srcLo.X + srcLo.W - DotInset - DotHalf;
            double srcY = srcLo.Y + HeaderH + srcPortIdx * PortRowH + PortRowH / 2;

            // Input dot center (left edge of target card)
            double tgtX = tgtLo.X + DotInset + DotHalf;
            double tgtY = tgtLo.Y + HeaderH + tgtPortIdx * PortRowH + PortRowH / 2;

            SubGraphCanvas.Children.Add(MakeBezierPath(srcX, srcY, tgtX, tgtY));
        }

        // ── draw node cards ──
        var bgBrush = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"];
        var borderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"];
        var secondaryBrush = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];
        var tertiaryBrush = (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"];

        foreach (var n in nodes)
        {
            var lo = layouts[n.Id];

            // Card border
            var card = new Border
            {
                Width = lo.W,
                Height = lo.H,
                Background = bgBrush,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4)
            };

            // Inner canvas for absolute positioning
            var inner = new Canvas { Width = lo.W, Height = lo.H };

            // ── Header ──
            var catColor = n.Category switch
            {
                NodeCategory.Input => "#2E8B57",
                NodeCategory.Processing => "#1E90FF",
                NodeCategory.Output => "#DC143C",
                _ => "#808080"
            };
            var header = new Border
            {
                Width = lo.W,
                Height = HeaderH,
                Background = ParseColorBrush(catColor),
                CornerRadius = new CornerRadius(4, 4, 0, 0)
            };
            string label = string.IsNullOrEmpty(n.DisplayName) ? n.NodeType : n.DisplayName;
            if (label.Length > 20) label = label[..18] + "..";
            var headerText = new TextBlock
            {
                Text = label,
                FontSize = 10,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Colors.White),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(6, 3, 6, 0)
            };
            header.Child = headerText;
            Canvas.SetLeft(header, 0); Canvas.SetTop(header, 0);
            inner.Children.Add(header);

            // ── Port rows ──
            for (int i = 0; i < lo.PortCount; i++)
            {
                double rowY = HeaderH + i * PortRowH;

                // Input port (left side)
                if (i < lo.Inputs.Count)
                {
                    var (name, color) = lo.Inputs[i];

                    // Dot
                    var dot = new Ellipse
                    {
                        Width = DotSize, Height = DotSize,
                        Fill = new SolidColorBrush(color)
                    };
                    Canvas.SetLeft(dot, DotInset);
                    Canvas.SetTop(dot, rowY + (PortRowH - DotSize) / 2);
                    inner.Children.Add(dot);

                    // Name
                    var txt = new TextBlock
                    {
                        Text = name,
                        FontSize = 10,
                        Foreground = secondaryBrush,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Canvas.SetLeft(txt, DotInset + DotSize + 3);
                    Canvas.SetTop(txt, rowY + 2);
                    inner.Children.Add(txt);
                }

                // Output port (right side)
                if (i < lo.Outputs.Count)
                {
                    var (name, color) = lo.Outputs[i];

                    // Dot
                    var dot = new Ellipse
                    {
                        Width = DotSize, Height = DotSize,
                        Fill = new SolidColorBrush(color)
                    };
                    Canvas.SetLeft(dot, lo.W - DotInset - DotSize);
                    Canvas.SetTop(dot, rowY + (PortRowH - DotSize) / 2);
                    inner.Children.Add(dot);

                    // Name (right-aligned)
                    double nameW = TextW(name, 10);
                    var txt = new TextBlock
                    {
                        Text = name,
                        FontSize = 10,
                        Foreground = secondaryBrush,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Canvas.SetLeft(txt, lo.W - DotInset - DotSize - 3 - nameW);
                    Canvas.SetTop(txt, rowY + 2);
                    inner.Children.Add(txt);
                }
            }

            // ── Parameter rows ──
            var visParams = n.Parameters.Where(kvp => !kvp.Key.StartsWith("_")).Take(5).ToList();
            for (int j = 0; j < visParams.Count; j++)
            {
                double pY = HeaderH + lo.PortCount * PortRowH + j * ParamRowH;
                var pText = new TextBlock
                {
                    Text = $"{visParams[j].Key}: {visParams[j].Value}",
                    FontSize = 9,
                    Foreground = tertiaryBrush,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = lo.W - 12
                };
                Canvas.SetLeft(pText, 6);
                Canvas.SetTop(pText, pY);
                inner.Children.Add(pText);
            }

            card.Child = inner;
            Canvas.SetLeft(card, lo.X);
            Canvas.SetTop(card, lo.Y);
            SubGraphCanvas.Children.Add(card);
        }

        // Size canvas to fit
        double maxRx = 0, maxBy = 0;
        foreach (var (_, lo) in layouts)
        {
            if (lo.X + lo.W > maxRx) maxRx = lo.X + lo.W;
            if (lo.Y + lo.H > maxBy) maxBy = lo.Y + lo.H;
        }
        SubGraphCanvas.Width = maxRx + CanvasPad;
        SubGraphCanvas.Height = maxBy + CanvasPad;
    }

    private static SolidColorBrush ParseColorBrush(string hex)
    {
        hex = hex.TrimStart('#');
        byte r = Convert.ToByte(hex[..2], 16);
        byte g = Convert.ToByte(hex[2..4], 16);
        byte b = Convert.ToByte(hex[4..6], 16);
        return new SolidColorBrush(Color.FromArgb(255, r, g, b));
    }

    private static Microsoft.UI.Xaml.Shapes.Path MakeBezierPath(double x1, double y1, double x2, double y2)
    {
        double cx = Math.Min(Math.Abs(x2 - x1) * 0.45, 60);

        var figure = new PathFigure { StartPoint = new Point(x1, y1) };
        figure.Segments.Add(new BezierSegment
        {
            Point1 = new Point(x1 + cx, y1),
            Point2 = new Point(x2 - cx, y2),
            Point3 = new Point(x2, y2)
        });

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);

        return new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = geometry,
            Stroke = new SolidColorBrush(Colors.Gray),
            StrokeThickness = 1.2
        };
    }

    // ──── Parameter editors ────

    private void BuildParameters(WorkflowNode node)
    {
        ParametersPanel.Children.Clear();
        if (node.Parameters.Count == 0) return;

        var app = (App)Application.Current;
        var vm = app.GetService<WorkflowEditorViewModel>();

        foreach (var kvp in node.Parameters)
        {
            var key = kvp.Key;
            if (key.StartsWith("_")) continue;

            var sp = new StackPanel { Spacing = 2 };
            sp.Children.Add(new TextBlock
            {
                Text = key,
                FontSize = 10,
                Foreground = (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"]
            });

            var tb = new TextBox
            {
                Text = kvp.Value,
                FontSize = 12
            };
            tb.TextChanged += (s, e) =>
            {
                node.Parameters[key] = tb.Text;
                vm.UpdateGeneratedCommand();
            };
            sp.Children.Add(tb);

            ParametersPanel.Children.Add(sp);
        }
    }
}
