using FluFlowMedia.Models;
using FluFlowMedia.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FluFlowMedia.Services;

public class CustomNodeEditorDialog
{
    private readonly CustomNodeEditorViewModel _vm;
    private readonly ILocalizationService _loc;
    private readonly IDialogService _dialogService;

    public CustomNodeEditorDialog(
        CustomNodeEditorViewModel vm,
        ILocalizationService loc,
        IDialogService dialogService)
    {
        _vm = vm;
        _loc = loc;
        _dialogService = dialogService;
    }

    /// <summary>Shows the editor dialog. Returns null if cancelled, or the configured VM if confirmed.</summary>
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

        // --- Basic Info ---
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

        // --- Input Ports ---
        panel.Children.Add(CreateSectionHeader("CustomNode_InputPorts.Header"));
        panel.Children.Add(BuildPortList(_vm.InputPorts, _vm.AddInputPortCommand, _vm.RemoveInputPortCommand, true));

        // --- Output Ports ---
        panel.Children.Add(CreateSectionHeader("CustomNode_OutputPorts.Header"));
        panel.Children.Add(BuildPortList(_vm.OutputPorts, _vm.AddOutputPortCommand, _vm.RemoveOutputPortCommand, true));

        // --- Parameters ---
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
        System.Collections.ObjectModel.ObservableCollection<EditablePort> ports,
        System.Windows.Input.ICommand addCommand,
        System.Windows.Input.ICommand removeCommand,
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
            // Rebuild port rows
            for (int i = grid.Children.Count - 1; i >= 0; i--)
            {
                if (grid.Children[i] is FrameworkElement fe
                    && Grid.GetRow(fe) > 0
                    && fe is not Button)
                {
                    grid.Children.RemoveAt(i);
                }
            }
            // Remove old button
            for (int i = grid.Children.Count - 1; i >= 0; i--)
            {
                if (grid.Children[i] is Button)
                    grid.Children.RemoveAt(i);
            }
            // Rebuild row definitions past header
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

    private void AddPortRow(Grid grid, int row, EditablePort port, System.Windows.Input.ICommand removeCommand)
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
        System.Collections.ObjectModel.ObservableCollection<EditableParameter> parameters,
        System.Windows.Input.ICommand addCommand,
        System.Windows.Input.ICommand removeCommand)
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
