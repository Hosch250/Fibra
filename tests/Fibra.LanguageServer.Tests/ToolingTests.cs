using System.Reflection;
using Fibra.Analyzers;
using Fibra.CodeFixes;
using Fibra.Generator;
using Fibra.LanguageServer.Fixes;
using Fibra.LanguageServer.Workspaces;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Fibra.LanguageServer.Tests;

/// <summary>The server has lists of what builds find by themselves. Without these tests, a new rule could be missing in editors.</summary>
public class ToolingTests
{
    [Fact]
    public void The_server_runs_every_analyzer() =>
        AssertSame(TypesIn<DiagnosticAnalyzer>(typeof(SetterAnalyzer).Assembly), FibraTooling.Analyzers.Select(a => a.GetType()));

    [Fact]
    public void The_server_has_every_code_fix() =>
        AssertSame(TypesIn<TextFixProvider>(typeof(TextFixProvider).Assembly), CSharpFixes.Providers.Select(p => p.GetType()));

    /// <summary>The server lowers .csxm files itself, instead of with <see cref="CsxGenerator"/>. <see cref="StylesheetGenerator"/> is only for running apps.</summary>
    [Fact]
    public void The_server_runs_every_other_generator() =>
        AssertSame(TypesIn<IIncrementalGenerator>(typeof(CsxGenerator).Assembly).Where(type => type != typeof(CsxGenerator) && type != typeof(StylesheetGenerator)),
            TypesIn<IIncrementalGenerator>(typeof(OwnGenerators).Assembly).Where(type => type.GetCustomAttribute<GeneratorAttribute>() is not null)
                .Select(type => type.BaseType!.GenericTypeArguments.Single()));

    private static IEnumerable<Type> TypesIn<T>(Assembly assembly) => assembly.GetTypes().Where(type => type.IsAssignableTo(typeof(T)) && !type.IsAbstract);

    private static void AssertSame(IEnumerable<Type> expected, IEnumerable<Type> actual) => Assert.Equal(Names(expected), Names(actual));

    private static IEnumerable<string> Names(IEnumerable<Type> types) => types.Select(type => type.Name).Order();
}
