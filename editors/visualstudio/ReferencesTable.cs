using System.Windows;
using Microsoft.VisualStudio.Shell.FindAllReferences;
using Microsoft.VisualStudio.Shell.TableControl;
using Microsoft.VisualStudio.Shell.TableManager;

namespace Fibra.VisualStudio;

/// <summary>The rows in the window with the references, with one definition above them.</summary>
internal sealed class ReferencesTable(AllReferences found, CodeColors colors) : WpfTableEntriesSnapshotBase
{
    /// <summary>The names of the columns that Visual Studio's C# support adds.</summary>
    private const string ContainingType = "ContainingTypeInfo", ContainingMember = "ContainingMemberInfo";

    public static readonly string[] Columns =
    [
        StandardTableKeyNames.Definition, StandardTableKeyNames.LineText, StandardTableKeyNames.DocumentName, StandardTableKeyNames.Line,
        StandardTableKeyNames.Column, StandardTableKeyNames.ProjectName, ContainingType, ContainingMember,
    ];

    private readonly Definition _definition = new(found.Symbol);

    public override int Count => found.References.Count;
    public override int VersionNumber => 1;

    public override bool TryGetValue(int index, string keyName, out object? content)
    {
        var (location, project, type, member, line) = found.References[index];
        content = keyName switch
        {
            StandardTableKeyNames.Definition => _definition,
            StandardTableKeyNames.LineText or StandardTableKeyNames.Text => string.Concat(line.Select(part => part.Text)),
            StandardTableKeyNames.DocumentName => location.Path,
            StandardTableKeyNames.Line => location.Range.Start.Line,
            StandardTableKeyNames.Column => location.Range.Start.Character,
            StandardTableKeyNames.ProjectName => project,
            ContainingType => type,
            ContainingMember => member,
            _ => null,
        };
        return content is not null;
    }

    public override bool TryCreateColumnContent(int index, string columnName, bool singleColumnView, out FrameworkElement? content)
    {
        content = columnName == StandardTableKeyNames.LineText ? colors.Show(found.References[index].Line) : null;
        return content is not null;
    }

    private sealed class Definition(string symbol) : DefinitionBucket(symbol, StandardTableDataSources.AnyDataSource, "Fibra")
    {
        public override bool TryGetValue(string key, out object? content)
        {
            content = null;
            return false;
        }
    }
}

/// <summary>All rows are there from the start.</summary>
internal sealed class ReferencesSource(ReferencesTable table) : ITableDataSource
{
    public string SourceTypeIdentifier => StandardTableDataSources.AnyDataSource;
    public string Identifier => "Fibra";
    public string DisplayName => "Fibra";

    public IDisposable Subscribe(ITableDataSink sink)
    {
        sink.AddSnapshot(table);
        sink.IsStable = true;
        return new Subscription();
    }

    private sealed class Subscription : IDisposable
    {
        public void Dispose() { }
    }
}
