using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluFlowMedia.Models;
using FluFlowMedia.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Windows.Input;

namespace FluFlowMedia.ViewModels;

public partial class EditablePort : ObservableObject
{
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private PortDataType _dataType = PortDataType.Video;
}

public partial class EditableParameter : ObservableObject
{
    [ObservableProperty] private string _key = string.Empty;
    [ObservableProperty] private string _defaultValue = string.Empty;
}

public partial class CustomNodeEditorViewModel : ObservableObject
{
    private readonly LocalizationService _loc;
    private readonly CustomNodeTemplateService _customNodeService;
    private string? _existingId;

    [ObservableProperty] private string _nodeName = string.Empty;
    [ObservableProperty] private string _description = string.Empty;
    [ObservableProperty] private NodeCategory _category = NodeCategory.Processing;
    [ObservableProperty] private string _iconGlyph = "";
    [ObservableProperty] private string _filterTemplate = string.Empty;

    public List<NodeCategory> CategoryOptions { get; } = new()
        { NodeCategory.Input, NodeCategory.Processing, NodeCategory.Output };

    public List<PortDataType> DataTypeOptions { get; } = new()
        { PortDataType.Video, PortDataType.Audio };

    public ObservableCollection<EditablePort> InputPorts { get; } = new();
    public ObservableCollection<EditablePort> OutputPorts { get; } = new();
    public ObservableCollection<EditableParameter> Parameters { get; } = new();

    public LocalizationService Loc => _loc;

    public CustomNodeEditorViewModel(
        LocalizationService loc,
        CustomNodeTemplateService customNodeService)
    {
        _loc = loc;
        _customNodeService = customNodeService;
        _existingId = null;
    }

    public void LoadTemplate(NodeTemplate template)
    {
        _existingId = template.NodeType;
        NodeName = template.DisplayName;
        Description = template.Description ?? string.Empty;
        Category = template.Category;
        IconGlyph = template.IconGlyph ?? "";

        InputPorts.Clear();
        foreach (var p in template.DefaultInputPorts)
            InputPorts.Add(new EditablePort { Name = p.Name, DataType = p.DataType });

        OutputPorts.Clear();
        foreach (var p in template.DefaultOutputPorts)
            OutputPorts.Add(new EditablePort { Name = p.Name, DataType = p.DataType });

        FilterTemplate = template.FilterTemplate ?? string.Empty;

        Parameters.Clear();
        foreach (var kv in template.DefaultParameters)
            Parameters.Add(new EditableParameter { Key = kv.Key, DefaultValue = kv.Value });
    }

    public NodeTemplate BuildTemplate()
    {
        var id = _existingId ?? $"custom:{Guid.NewGuid():N}";

        return new NodeTemplate
        {
            NodeType = id,
            DisplayName = NodeName,
            Category = Category,
            Description = Description,
            IconGlyph = IconGlyph,
            DefaultInputPorts = InputPorts.Select(p => new NodePort
            {
                Name = p.Name,
                Direction = PortDirection.Input,
                DataType = p.DataType
            }).ToList(),
            DefaultOutputPorts = OutputPorts.Select(p => new NodePort
            {
                Name = p.Name,
                Direction = PortDirection.Output,
                DataType = p.DataType
            }).ToList(),
            FilterTemplate = FilterTemplate?.Trim() ?? "",
            DefaultParameters = Parameters
                .Where(p => !string.IsNullOrWhiteSpace(p.Key))
                .ToDictionary(p => p.Key, p => p.DefaultValue)
        };
    }

    public bool IsValid => !string.IsNullOrWhiteSpace(NodeName);

    [RelayCommand]
    private void AddInputPort()
        => InputPorts.Add(new EditablePort { Name = $"Input {InputPorts.Count + 1}" });

    [RelayCommand]
    private void RemoveInputPort(EditablePort? port)
    {
        if (port != null)
            InputPorts.Remove(port);
    }

    [RelayCommand]
    private void AddOutputPort()
        => OutputPorts.Add(new EditablePort { Name = $"Output {OutputPorts.Count + 1}" });

    [RelayCommand]
    private void RemoveOutputPort(EditablePort? port)
    {
        if (port != null)
            OutputPorts.Remove(port);
    }

    [RelayCommand]
    private void AddParameter()
        => Parameters.Add(new EditableParameter());

    [RelayCommand]
    private void RemoveParameter(EditableParameter? param)
    {
        if (param != null)
            Parameters.Remove(param);
    }

    public async Task<bool> SaveAsync()
    {
        if (!IsValid) return false;
        var template = BuildTemplate();
        await _customNodeService.SaveAsync(template);
        return true;
    }
}

public class CustomNodeEditorDialog
{
    private readonly CustomNodeEditorViewModel _vm;
    private readonly LocalizationService _loc;
    private readonly DialogService _dialogService;

    public CustomNodeEditorDialog(
        CustomNodeEditorViewModel vm,
        LocalizationService loc,
        DialogService dialogService)
    {
        _vm = vm;
        _loc = loc;
        _dialogService = dialogService;
    }

    public async Task<CustomNodeEditorViewModel?> ShowAsync(Window? window)
    {
        var scrollViewer = new ScrollViewer
        {
            MaxHeight = 520,
            Content = BuildContent()
        };

        var dialog = new ContentDialog
        {
            Title = _loc["CustomNode_EditorTitle"],
            Content = scrollViewer,
            PrimaryButtonText = _loc["Dialog_OK"],
            CloseButtonText = _loc["Dialog_Cancel"],
            XamlRoot = window?.Content?.XamlRoot,
            DefaultButton = ContentDialogButton.Primary
        };

        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary ? _vm : null;
    }

    private StackPanel BuildContent()
    {
        var panel = new StackPanel { Spacing = 12 };

        panel.Children.Add(CreateSectionHeader("CustomNode_Name.Header"));
        panel.Children.Add(CreateTextBox(_vm.NodeName, v => _vm.NodeName = v, "CustomNode_Name.Header"));

        panel.Children.Add(CreateSectionHeader("CustomNode_Description.Header"));
        panel.Children.Add(CreateTextBox(_vm.Description, v => _vm.Description = v, "CustomNode_Description.Header"));

        panel.Children.Add(CreateSectionHeader("CustomNode_Category.Header"));
        var categoryBox = new ComboBox
        {
            ItemsSource = _vm.CategoryOptions,
            SelectedItem = _vm.Category,
            Margin = new Thickness(0, 0, 0, 4)
        };
        categoryBox.SelectionChanged += (_, _) =>
        {
            if (categoryBox.SelectedItem is NodeCategory cat)
                _vm.Category = cat;
        };
        panel.Children.Add(categoryBox);

        panel.Children.Add(CreateSectionHeader("CustomNode_FilterTemplate.Header"));
        panel.Children.Add(CreateTextBox(_vm.FilterTemplate, v => _vm.FilterTemplate = v, "CustomNode_FilterTemplate.Header"));

        panel.Children.Add(CreateSectionHeader("CustomNode_InputPorts.Header"));
        panel.Children.Add(BuildPortList(_vm.InputPorts, _vm.AddInputPortCommand, _vm.RemoveInputPortCommand, true));

        panel.Children.Add(CreateSectionHeader("CustomNode_OutputPorts.Header"));
        panel.Children.Add(BuildPortList(_vm.OutputPorts, _vm.AddOutputPortCommand, _vm.RemoveOutputPortCommand, true));

        panel.Children.Add(CreateSectionHeader("CustomNode_Parameters.Header"));
        panel.Children.Add(BuildParameterList(_vm.Parameters, _vm.AddParameterCommand, _vm.RemoveParameterCommand));

        return panel;
    }

    private TextBlock CreateSectionHeader(string locKey)
    {
        return new TextBlock
        {
            Text = _loc[locKey],
            Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
            Margin = new Thickness(0, 4, 0, 0)
        };
    }

    private TextBox CreateTextBox(string value, Action<string> setter, string placeholderKey)
    {
        var box = new TextBox { Text = value, MinWidth = 300, PlaceholderText = _loc[placeholderKey] };
        box.TextChanged += (_, _) => setter(box.Text);
        return box;
    }

    private Grid BuildPortList(
        ObservableCollection<EditablePort> ports,
        ICommand addCommand,
        ICommand removeCommand,
        bool showAdd)
    {
        var grid = CreatePortGrid();

        int row = 1;
        foreach (var port in ports)
        {
            AddPortRow(grid, row, port, removeCommand);
            row++;
        }

        if (showAdd)
        {
            var addBtn = new Button
            {
                Content = "+",
                Margin = new Thickness(0, 4, 0, 0),
                Command = addCommand,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            Grid.SetRow(addBtn, row);
            Grid.SetColumnSpan(addBtn, 3);
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.Children.Add(addBtn);
        }

        ports.CollectionChanged += (_, _) =>
        {
            for (int i = grid.Children.Count - 1; i >= 0; i--)
            {
                if (grid.Children[i] is FrameworkElement fe
                    && Grid.GetRow(fe) > 0
                    && fe is not Button)
                {
                    grid.Children.RemoveAt(i);
                }
            }
            for (int i = grid.Children.Count - 1; i >= 0; i--)
            {
                if (grid.Children[i] is Button)
                    grid.Children.RemoveAt(i);
            }
            while (grid.RowDefinitions.Count > 1)
                grid.RowDefinitions.RemoveAt(grid.RowDefinitions.Count - 1);

            int r = 1;
            foreach (var port in ports)
            {
                AddPortRow(grid, r, port, removeCommand);
                r++;
            }

            if (showAdd)
            {
                var addBtn = new Button
                {
                    Content = "+",
                    Margin = new Thickness(0, 4, 0, 0),
                    Command = addCommand,
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                Grid.SetRow(addBtn, r);
                Grid.SetColumnSpan(addBtn, 3);
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid.Children.Add(addBtn);
            }
        };

        return grid;
    }

    private Grid CreatePortGrid()
    {
        var grid = new Grid { ColumnSpacing = 6, Margin = new Thickness(0, 2, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        return grid;
    }

    private void AddPortRow(Grid grid, int row, EditablePort port, ICommand removeCommand)
    {
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var nameBox = new TextBox { Text = port.Name, MinWidth = 120 };
        nameBox.TextChanged += (_, _) => port.Name = nameBox.Text;
        Grid.SetRow(nameBox, row);
        Grid.SetColumn(nameBox, 0);
        grid.Children.Add(nameBox);

        var typeBox = new ComboBox
        {
            ItemsSource = _vm.DataTypeOptions,
            SelectedItem = port.DataType,
            Width = 100
        };
        typeBox.SelectionChanged += (_, _) =>
        {
            if (typeBox.SelectedItem is PortDataType dt)
                port.DataType = dt;
        };
        Grid.SetRow(typeBox, row);
        Grid.SetColumn(typeBox, 1);
        grid.Children.Add(typeBox);

        var delBtn = new Button
        {
            Content = "X",
            Command = removeCommand,
            CommandParameter = port,
            Width = 32,
            Height = 32,
            Padding = new Thickness(0)
        };
        Grid.SetRow(delBtn, row);
        Grid.SetColumn(delBtn, 2);
        grid.Children.Add(delBtn);
    }

    private Grid BuildParameterList(
        ObservableCollection<EditableParameter> parameters,
        ICommand addCommand,
        ICommand removeCommand)
    {
        var grid = new Grid { ColumnSpacing = 6, Margin = new Thickness(0, 2, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        void Rebuild()
        {
            for (int i = grid.Children.Count - 1; i >= 0; i--)
            {
                if (grid.Children[i] is FrameworkElement fe && Grid.GetRow(fe) > 0)
                    grid.Children.RemoveAt(i);
            }
            while (grid.RowDefinitions.Count > 1)
                grid.RowDefinitions.RemoveAt(grid.RowDefinitions.Count - 1);

            int r = 1;
            foreach (var param in parameters)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                var keyBox = new TextBox { Text = param.Key, MinWidth = 100, PlaceholderText = _loc["CustomNode_ParamKey.Header"] };
                keyBox.TextChanged += (_, _) => param.Key = keyBox.Text;
                Grid.SetRow(keyBox, r);
                Grid.SetColumn(keyBox, 0);
                grid.Children.Add(keyBox);

                var valBox = new TextBox { Text = param.DefaultValue, MinWidth = 100, PlaceholderText = _loc["CustomNode_DefaultValue.Header"] };
                valBox.TextChanged += (_, _) => param.DefaultValue = valBox.Text;
                Grid.SetRow(valBox, r);
                Grid.SetColumn(valBox, 1);
                grid.Children.Add(valBox);

                var delBtn = new Button
                {
                    Content = "X",
                    Command = removeCommand,
                    CommandParameter = param,
                    Width = 32,
                    Height = 32,
                    Padding = new Thickness(0)
                };
                Grid.SetRow(delBtn, r);
                Grid.SetColumn(delBtn, 2);
                grid.Children.Add(delBtn);

                r++;
            }

            var addBtn = new Button
            {
                Content = "+",
                Margin = new Thickness(0, 4, 0, 0),
                Command = addCommand,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            Grid.SetRow(addBtn, r);
            Grid.SetColumnSpan(addBtn, 3);
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.Children.Add(addBtn);
        }

        Rebuild();

        parameters.CollectionChanged += (_, _) => Rebuild();

        return grid;
    }
}
