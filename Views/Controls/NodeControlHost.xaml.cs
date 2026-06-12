using FluFlowMedia.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FluFlowMedia.Views.Controls;

public sealed partial class NodeControlHost : UserControl
{
    public static readonly DependencyProperty NodeProperty =
        DependencyProperty.Register(nameof(Node), typeof(WorkflowNode), typeof(NodeControlHost),
            new PropertyMetadata(null, OnNodeChanged));

    public WorkflowNode? Node
    {
        get => (WorkflowNode?)GetValue(NodeProperty);
        set => SetValue(NodeProperty, value);
    }

    public NodeControlHost()
    {
        InitializeComponent();
    }

    private static void OnNodeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is NodeControlHost host && e.NewValue is WorkflowNode node)
        {
            host.HostGrid.Children.Clear();
            UserControl control = node.SubGraph != null
                ? new SubGraphNodeControl { Node = node }
                : new WorkflowNodeControl { Node = node };
            host.HostGrid.Children.Add(control);

            // Sync model dimensions to actual rendered size for drag clamping
            control.SizeChanged += (s, args) =>
            {
                node.Width = args.NewSize.Width;
                node.Height = args.NewSize.Height;
            };
        }
    }
}
