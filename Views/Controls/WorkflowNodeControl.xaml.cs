using FluFlowMedia.Models;
using FluFlowMedia.Services;
using FluFlowMedia.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace FluFlowMedia.Views.Controls;

public sealed partial class WorkflowNodeControl : UserControl
{
    private readonly ILocalizationService _loc;

    public static readonly DependencyProperty NodeProperty =
        DependencyProperty.Register(nameof(Node), typeof(WorkflowNode), typeof(WorkflowNodeControl),
            new PropertyMetadata(null, OnNodeChanged));

    public WorkflowNode Node
    {
        get => (WorkflowNode)GetValue(NodeProperty);
        set => SetValue(NodeProperty, value);
    }

    public WorkflowNodeControl()
    {
        InitializeComponent();
        _loc = ((App)Application.Current).GetService<ILocalizationService>();
        _loc.LanguageChanged += OnLanguageChanged;
        Unloaded += (s, e) => _loc.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged(string lang)
    {
        if (Node != null)
            BuildParameterInputs(Node);
    }

    private static void OnNodeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WorkflowNodeControl control && e.NewValue is WorkflowNode node)
        {
            control.BuildParameterInputs(node);
            control.BuildEditablePorts(node);
        }
    }

    private string GetParamLabel(string key)
    {
        var label = _loc[$"Param_{key}"];
        return label.StartsWith("[[") ? key : label;
    }

    private void BuildParameterInputs(WorkflowNode node)
    {
        ParametersPanel.Children.Clear();

        if (node.Parameters.Count == 0) return;

        var formatOptions = OutputFormatCatalog.GetFormats(node.NodeType);
        var app = (App)Application.Current;
        var vm = app.GetService<WorkflowEditorViewModel>();

        foreach (var kvp in node.Parameters)
        {
            var sp = new StackPanel { Spacing = 2 };
            var key = kvp.Key;

            // Label row with pin button
            var labelRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            var isPinned = vm.QuickParameters.Any(q => q.SourceNodeId == node.Id && q.SourceParamKey == key);
            var pinBtn = new Button
            {
                Width = 18,
                Height = 18,
                Padding = new Thickness(0),
                Background = null,
                BorderThickness = new Thickness(0),
                Content = new FontIcon
                {
                    FontSize = 10,
                    Glyph = "",
                    Foreground = isPinned
                        ? (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"]
                        : (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"]
                },
            };
            ToolTipService.SetToolTip(pinBtn, isPinned ? _loc["QuickParam_Pinned"] : _loc["QuickParam_PinTooltip"]);
            pinBtn.Click += async (s, e) =>
            {
                var currentVm = ((App)Application.Current).GetService<WorkflowEditorViewModel>();
                if (currentVm.QuickParameters.Any(q => q.SourceNodeId == node.Id && q.SourceParamKey == key))
                    return;

                var dialog = new ContentDialog
                {
                    Title = _loc["QuickParam_NamePrompt"],
                    XamlRoot = this.XamlRoot,
                    PrimaryButtonText = _loc["NodeControl_OK"] ?? "OK",
                    CloseButtonText = _loc["NodeControl_Cancel"] ?? "Cancel",
                    DefaultButton = ContentDialogButton.Primary,
                    Content = new TextBox
                    {
                        Text = GetParamLabel(key),
                        Margin = new Thickness(0, 8, 0, 0)
                    }
                };

                var result = await dialog.ShowAsync();
                if (result == ContentDialogResult.Primary && dialog.Content is TextBox nameBox)
                {
                    var displayName = string.IsNullOrWhiteSpace(nameBox.Text) ? GetParamLabel(key) : nameBox.Text.Trim();
                    currentVm.AddQuickParameter(node.Id, key, displayName);
                }
            };
            labelRow.Children.Add(pinBtn);

            labelRow.Children.Add(new TextBlock
            {
                Text = GetParamLabel(kvp.Key),
                FontSize = 10,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"]
            });
            sp.Children.Add(labelRow);

            if (key == "format" && formatOptions.Count > 0)
            {
                var combo = new ComboBox
                {
                    FontSize = 12,
                    ItemsSource = formatOptions.Keys.ToList(),
                    SelectedItem = kvp.Value
                };
                combo.SelectionChanged += (s, e) =>
                {
                    if (combo.SelectedItem is string selectedFormat && formatOptions.TryGetValue(selectedFormat, out var info))
                    {
                        node.Parameters["format"] = selectedFormat;
                        if (node.Parameters.ContainsKey("codec"))
                            node.Parameters["codec"] = info.DefaultCodec;
                        var app2 = (App)Application.Current;
                        var vm2 = app2.GetService<WorkflowEditorViewModel>();
                        vm2.UpdateGeneratedCommand();
                        BuildParameterInputs(node);
                    }
                };
                sp.Children.Add(combo);
            }
            else
            {
                var tb = new TextBox
                {
                    Text = kvp.Value,
                    FontSize = 12
                };
                tb.TextChanged += (s, e) =>
                {
                    node.Parameters[key] = tb.Text;
                    var app2 = (App)Application.Current;
                    var vm2 = app2.GetService<WorkflowEditorViewModel>();
                    vm2.UpdateGeneratedCommand();
                };
                sp.Children.Add(tb);
            }

            ParametersPanel.Children.Add(sp);
        }
    }

    private void BuildEditablePorts(WorkflowNode node)
    {
        var isExternal = node.Category == NodeCategory.ExternalInterface;
        EditablePortsPanel.Visibility = isExternal ? Visibility.Visible : Visibility.Collapsed;
        EditablePortsPanel.Children.Clear();

        if (!isExternal) return;

        var isInput = node.NodeType == "external_input";
        var ports = isInput ? node.OutputPorts : node.InputPorts;
        var dataTypes = new List<PortDataType> { PortDataType.Video, PortDataType.Audio, PortDataType.Subtitle, PortDataType.File, PortDataType.Generic };

        // Header
        var header = new TextBlock
        {
            Text = isInput ? _loc["ExternalInterface_OutputPorts"] : _loc["ExternalInterface_InputPorts"],
            FontSize = 10,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            Margin = new Thickness(0, 0, 0, 2)
        };
        EditablePortsPanel.Children.Add(header);

        void RebuildPortRows()
        {
            // Remove existing port rows and add button (keep header at index 0)
            while (EditablePortsPanel.Children.Count > 1)
                EditablePortsPanel.Children.RemoveAt(EditablePortsPanel.Children.Count - 1);

            foreach (var port in ports)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };

                var nameBox = new TextBox
                {
                    Text = port.Name,
                    FontSize = 11,
                    Width = 80,
                    PlaceholderText = _loc["CustomNode_PortName.Header"]
                };
                nameBox.TextChanged += (_, _) => port.Name = nameBox.Text;
                row.Children.Add(nameBox);

                var typeBox = new ComboBox
                {
                    ItemsSource = dataTypes,
                    SelectedItem = port.DataType,
                    FontSize = 11,
                    Width = 70
                };
                typeBox.SelectionChanged += (_, _) =>
                {
                    if (typeBox.SelectedItem is PortDataType dt)
                        port.DataType = dt;
                };
                row.Children.Add(typeBox);

                var delBtn = new Button
                {
                    Content = "X",
                    FontSize = 10,
                    Width = 24,
                    Height = 24,
                    Padding = new Thickness(0),
                    Tag = port
                };
                delBtn.Click += (_, _) =>
                {
                    ports.Remove(port);
                    var app = (App)Application.Current;
                    var vm = app.GetService<WorkflowEditorViewModel>();
                    vm.UpdateGeneratedCommand();
                    RebuildPortRows();
                };
                row.Children.Add(delBtn);

                EditablePortsPanel.Children.Add(row);
            }

            // Add button
            var addBtn = new Button
            {
                Content = "+",
                FontSize = 12,
                Width = 28,
                Height = 28,
                Padding = new Thickness(0),
                Margin = new Thickness(0, 2, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            addBtn.Click += (_, _) =>
            {
                var newPort = new NodePort
                {
                    Name = isInput ? $"in{ports.Count + 1}" : $"out{ports.Count + 1}",
                    Direction = isInput ? PortDirection.Output : PortDirection.Input,
                    DataType = PortDataType.Video,
                    ParentNodeId = node.Id
                };
                ports.Add(newPort);
                var app = (App)Application.Current;
                var vm = app.GetService<WorkflowEditorViewModel>();
                vm.UpdateGeneratedCommand();
                RebuildPortRows();
            };
            EditablePortsPanel.Children.Add(addBtn);

            // Force layout update so changes are visible immediately
            EditablePortsPanel.UpdateLayout();
            NodeRoot.UpdateLayout();
            UpdateLayout();
            node.Height = ActualHeight;
        }

        RebuildPortRows();
    }

    private void OnNodeTapped(object sender, TappedRoutedEventArgs e)
    {
        if (Node == null) return;
        var app = (App)Application.Current;
        var vm = app.GetService<WorkflowEditorViewModel>();
        vm.SelectNodeCommand.Execute(Node);
        e.Handled = true;
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (Node == null) return;
        var app = (App)Application.Current;
        var vm = app.GetService<WorkflowEditorViewModel>();
        vm.RemoveNodeCommand.Execute(Node.Id);
    }
}
