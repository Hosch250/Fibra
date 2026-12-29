using System.Runtime.InteropServices;
using Microsoft.VisualStudio.Shell;

namespace Fibra.VisualStudio;

/// <summary>Only here for the service that hears about renames. Fibra.pkgdef registers both, so Visual Studio loads this for the first rename.</summary>
[Guid("5C0B7A0E-3C53-4B7F-9B1C-2C0E6C6E9C11")]
public sealed class FibraPackage : AsyncPackage
{
    protected override Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
    {
        AddService(typeof(CSharpRenames), (_, _, _) => Task.FromResult<object?>(new CSharpRenames()), promote: true);
        return Task.CompletedTask;
    }
}
