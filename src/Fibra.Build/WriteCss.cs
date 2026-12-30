using System.Text;
using Fibra.Compiler.Css;
using Microsoft.Build.Framework;

namespace Fibra.Build;

/// <summary>Writes the CSS that goes into the bundle. In .module.css files, the names of classes and @keyframes get the suffix that the constants have (spec 5.12).</summary>
public sealed class WriteCss : Microsoft.Build.Utilities.Task
{
    /// <summary>Their metadata OutputFile says where to.</summary>
    [Required] public ITaskItem[] Files { get; set; } = [];

    [Required] public string AssemblyName { get; set; } = "";
    [Required] public string ProjectDirectory { get; set; } = "";

    public override bool Execute()
    {
        foreach (var file in Files)
        {
            var output = file.GetMetadata("OutputFile");
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            File.WriteAllText(output, Read(file.GetMetadata("FullPath")), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        return !Log.HasLoggedErrors;
    }

    private string Read(string path) =>
        CssModule.ForBundle(File.ReadAllText(path), AssemblyName, CssFiles.RelativePath(ProjectDirectory, path));
}
