using FluFlowMedia.Models;
using FluFlowMedia.Services;

namespace FluFlowMedia.ViewModels;

public static class NodeTemplateCatalog
{
    public static List<NodeTemplate> CreateAll(LocalizationService loc) => new()
    {
        // --- Input Nodes ---
        new NodeTemplate
        {
            NodeType = "file_input", DisplayName = loc["Node_file_input_DisplayName"], Category = NodeCategory.Input,
            Description = loc["Node_file_input_Description"],
            IconGlyph = "",
            DefaultOutputPorts = new()
            {
                new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video },
                new() { Name = loc["Port_Audio"], Direction = PortDirection.Output, DataType = PortDataType.Audio }
            },
            DefaultParameters = new() { ["filePath"] = "" }
        },
        new NodeTemplate
        {
            NodeType = "image_input", DisplayName = loc["Node_image_input_DisplayName"], Category = NodeCategory.Input,
            Description = loc["Node_image_input_Description"],
            IconGlyph = "",
            DefaultOutputPorts = new()
            {
                new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video }
            },
            DefaultParameters = new() { ["filePath"] = "" }
        },
        new NodeTemplate
        {
            NodeType = "audio_input", DisplayName = loc["Node_audio_input_DisplayName"], Category = NodeCategory.Input,
            Description = loc["Node_audio_input_Description"],
            IconGlyph = "",
            DefaultOutputPorts = new()
            {
                new() { Name = loc["Port_Audio"], Direction = PortDirection.Output, DataType = PortDataType.Audio }
            },
            DefaultParameters = new() { ["filePath"] = "" }
        },

        // --- Processing Nodes ---
        new NodeTemplate
        {
            NodeType = "scale", DisplayName = loc["Node_scale_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_scale_Description"],
            IconGlyph = "",
            DefaultInputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video } },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["width"] = "1920", ["height"] = "1080" }
        },
        new NodeTemplate
        {
            NodeType = "crop", DisplayName = loc["Node_crop_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_crop_Description"],
            IconGlyph = "",
            DefaultInputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video } },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["w"] = "1920", ["h"] = "1080", ["x"] = "0", ["y"] = "0" }
        },
        new NodeTemplate
        {
            NodeType = "trim", DisplayName = loc["Node_trim_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_trim_Description"],
            IconGlyph = "",
            DefaultInputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video } },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["start"] = "0", ["end"] = "60" }
        },
        new NodeTemplate
        {
            NodeType = "volume", DisplayName = loc["Node_volume_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_volume_Description"],
            IconGlyph = "",
            DefaultInputPorts = new() { new() { Name = loc["Port_Audio"], Direction = PortDirection.Input, DataType = PortDataType.Audio } },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Audio"], Direction = PortDirection.Output, DataType = PortDataType.Audio } },
            DefaultParameters = new() { ["volume"] = "1.0" }
        },
        new NodeTemplate
        {
            NodeType = "flip", DisplayName = loc["Node_flip_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_flip_Description"],
            IconGlyph = "",
            DefaultInputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video } },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["direction"] = "horizontal" }
        },
        new NodeTemplate
        {
            NodeType = "fade", DisplayName = loc["Node_fade_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_fade_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video },
                new() { Name = loc["Port_Audio"], Direction = PortDirection.Input, DataType = PortDataType.Audio }
            },
            DefaultOutputPorts = new()
            {
                new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video },
                new() { Name = loc["Port_Audio"], Direction = PortDirection.Output, DataType = PortDataType.Audio }
            },
            DefaultParameters = new() { ["type"] = "in", ["start"] = "0", ["duration"] = "1" }
        },
        new NodeTemplate
        {
            NodeType = "speed", DisplayName = loc["Node_speed_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_speed_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video },
                new() { Name = loc["Port_Audio"], Direction = PortDirection.Input, DataType = PortDataType.Audio }
            },
            DefaultOutputPorts = new()
            {
                new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video },
                new() { Name = loc["Port_Audio"], Direction = PortDirection.Output, DataType = PortDataType.Audio }
            },
            DefaultParameters = new() { ["speed"] = "1.0" }
        },
        new NodeTemplate
        {
            NodeType = "concat", DisplayName = loc["Node_concat_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_concat_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Video1"], Direction = PortDirection.Input, DataType = PortDataType.Video },
                new() { Name = loc["Port_Video2"], Direction = PortDirection.Input, DataType = PortDataType.Video },
                new() { Name = loc["Port_Audio1"], Direction = PortDirection.Input, DataType = PortDataType.Audio },
                new() { Name = loc["Port_Audio2"], Direction = PortDirection.Input, DataType = PortDataType.Audio }
            },
            DefaultOutputPorts = new()
            {
                new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video },
                new() { Name = loc["Port_Audio"], Direction = PortDirection.Output, DataType = PortDataType.Audio }
            },
            DefaultParameters = new()
        },
        new NodeTemplate
        {
            NodeType = "rotate", DisplayName = loc["Node_rotate_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_rotate_Description"],
            IconGlyph = "",
            DefaultInputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video } },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["angle"] = "90", ["custom_angle"] = "0" }
        },
        new NodeTemplate
        {
            NodeType = "fps", DisplayName = loc["Node_fps_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_fps_Description"],
            IconGlyph = "",
            DefaultInputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video } },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["fps"] = "30" }
        },
        new NodeTemplate
        {
            NodeType = "eq", DisplayName = loc["Node_eq_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_eq_Description"],
            IconGlyph = "",
            DefaultInputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video } },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["brightness"] = "0", ["contrast"] = "1.0", ["saturation"] = "1.0", ["gamma"] = "1.0" }
        },
        new NodeTemplate
        {
            NodeType = "pad", DisplayName = loc["Node_pad_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_pad_Description"],
            IconGlyph = "",
            DefaultInputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video } },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["width"] = "1920", ["height"] = "1080", ["x"] = "0", ["y"] = "0", ["color"] = "black" }
        },
        new NodeTemplate
        {
            NodeType = "reverse", DisplayName = loc["Node_reverse_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_reverse_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video },
                new() { Name = loc["Port_Audio"], Direction = PortDirection.Input, DataType = PortDataType.Audio }
            },
            DefaultOutputPorts = new()
            {
                new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video },
                new() { Name = loc["Port_Audio"], Direction = PortDirection.Output, DataType = PortDataType.Audio }
            },
            DefaultParameters = new()
        },
        new NodeTemplate
        {
            NodeType = "loudnorm", DisplayName = loc["Node_loudnorm_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_loudnorm_Description"],
            IconGlyph = "",
            DefaultInputPorts = new() { new() { Name = loc["Port_Audio"], Direction = PortDirection.Input, DataType = PortDataType.Audio } },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Audio"], Direction = PortDirection.Output, DataType = PortDataType.Audio } },
            DefaultParameters = new() { ["target"] = "-23" }
        },
        new NodeTemplate
        {
            NodeType = "adelay", DisplayName = loc["Node_adelay_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_adelay_Description"],
            IconGlyph = "",
            DefaultInputPorts = new() { new() { Name = loc["Port_Audio"], Direction = PortDirection.Input, DataType = PortDataType.Audio } },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Audio"], Direction = PortDirection.Output, DataType = PortDataType.Audio } },
            DefaultParameters = new() { ["delay"] = "0" }
        },

        // --- Multi-input nodes ---
        new NodeTemplate
        {
            NodeType = "hstack", DisplayName = loc["Node_hstack_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_hstack_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Video1"], Direction = PortDirection.Input, DataType = PortDataType.Video },
                new() { Name = loc["Port_Video2"], Direction = PortDirection.Input, DataType = PortDataType.Video }
            },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["inputs"] = "2" }
        },
        new NodeTemplate
        {
            NodeType = "vstack", DisplayName = loc["Node_vstack_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_vstack_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Video1"], Direction = PortDirection.Input, DataType = PortDataType.Video },
                new() { Name = loc["Port_Video2"], Direction = PortDirection.Input, DataType = PortDataType.Video }
            },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["inputs"] = "2" }
        },
        new NodeTemplate
        {
            NodeType = "overlay", DisplayName = loc["Node_overlay_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_overlay_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Video1"] /* background */, Direction = PortDirection.Input, DataType = PortDataType.Video },
                new() { Name = loc["Port_Video2"] /* overlay */, Direction = PortDirection.Input, DataType = PortDataType.Video }
            },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["x"] = "0", ["y"] = "0" }
        },
        new NodeTemplate
        {
            NodeType = "xstack", DisplayName = loc["Node_xstack_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_xstack_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Video1"], Direction = PortDirection.Input, DataType = PortDataType.Video },
                new() { Name = loc["Port_Video2"], Direction = PortDirection.Input, DataType = PortDataType.Video }
            },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Video"], Direction = PortDirection.Output, DataType = PortDataType.Video } },
            DefaultParameters = new() { ["grid"] = "2x1" }
        },
        new NodeTemplate
        {
            NodeType = "amix", DisplayName = loc["Node_amix_DisplayName"], Category = NodeCategory.Processing,
            Description = loc["Node_amix_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Audio1"], Direction = PortDirection.Input, DataType = PortDataType.Audio },
                new() { Name = loc["Port_Audio2"], Direction = PortDirection.Input, DataType = PortDataType.Audio }
            },
            DefaultOutputPorts = new() { new() { Name = loc["Port_Audio"], Direction = PortDirection.Output, DataType = PortDataType.Audio } },
            DefaultParameters = new() { ["inputs"] = "2" }
        },

        // --- External Interface Nodes ---
        new NodeTemplate
        {
            NodeType = "external_input", DisplayName = loc["Node_external_input_DisplayName"], Category = NodeCategory.ExternalInterface,
            Description = loc["Node_external_input_Description"],
            IconGlyph = "",
            DefaultInputPorts = new(),
            DefaultOutputPorts = new(),
            DefaultParameters = new()
        },
        new NodeTemplate
        {
            NodeType = "external_output", DisplayName = loc["Node_external_output_DisplayName"], Category = NodeCategory.ExternalInterface,
            Description = loc["Node_external_output_Description"],
            IconGlyph = "",
            DefaultInputPorts = new(),
            DefaultOutputPorts = new(),
            DefaultParameters = new()
        },

        // --- Output Nodes ---
        new NodeTemplate
        {
            NodeType = "file_output", DisplayName = loc["Node_file_output_DisplayName"], Category = NodeCategory.Output,
            Description = loc["Node_file_output_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video },
                new() { Name = loc["Port_Audio"], Direction = PortDirection.Input, DataType = PortDataType.Audio }
            },
            DefaultParameters = new() { ["format"] = "MP4", ["outputName"] = "output", ["codec"] = "libx264", ["crf"] = "23" }
        },
        new NodeTemplate
        {
            NodeType = "audio_output", DisplayName = loc["Node_audio_output_DisplayName"], Category = NodeCategory.Output,
            Description = loc["Node_audio_output_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Audio"], Direction = PortDirection.Input, DataType = PortDataType.Audio }
            },
            DefaultParameters = new() { ["format"] = "M4A", ["outputName"] = "output", ["codec"] = "aac", ["bitrate"] = "192k" }
        },
        new NodeTemplate
        {
            NodeType = "image_output", DisplayName = loc["Node_image_output_DisplayName"], Category = NodeCategory.Output,
            Description = loc["Node_image_output_Description"],
            IconGlyph = "",
            DefaultInputPorts = new()
            {
                new() { Name = loc["Port_Video"], Direction = PortDirection.Input, DataType = PortDataType.Video }
            },
            DefaultParameters = new() { ["format"] = "PNG", ["outputName"] = "output" }
        },
    };
}
