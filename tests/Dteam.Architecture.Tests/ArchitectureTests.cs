using System.Reflection;
using NetArchTest.Rules;
using Shouldly;

namespace Dteam.Architecture.Tests;

public sealed class ArchitectureTests
{
    private static readonly string[] _moduleNames =
    [
        "Dteam.Taxonomy",
        "Dteam.Maintenance",
        "Dteam.Inventory",
        "Dteam.Visualization",
        "Dteam.Administration",
    ];

    private static readonly Assembly[] _moduleAssemblies =
    [
        .. _moduleNames.Select(Assembly.Load),
    ];

    private static readonly Assembly _contractsAssembly = Assembly.Load("Dteam.Contracts");
    private static readonly Assembly _sharedAssembly = Assembly.Load("Dteam.Shared");
    private static readonly Assembly _mobileAssembly = Assembly.Load("Dteam.Mobile");

    [Fact]
    public void Domain_Should_Not_Depend_On_Infrastructure_Endpoints_Or_Frameworks()
    {
        string[] forbidden =
        [
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            "Microsoft.AspNetCore",
        ];

        foreach (Assembly assembly in _moduleAssemblies)
        {
            string modulePrefix = assembly.GetName().Name!;
            string[] allForbidden =
            [
                $"{modulePrefix}.Infrastructure",
                $"{modulePrefix}.Endpoints",
                .. forbidden,
            ];

            TestResult result = Types.InAssembly(assembly)
                .That()
                .ResideInNamespaceStartingWith($"{modulePrefix}.Domain")
                .ShouldNot()
                .HaveDependencyOnAny(allForbidden)
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(
                $"Domain layer in {modulePrefix} has forbidden dependencies: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void Application_Should_Not_Depend_On_Infrastructure_Or_Endpoints()
    {
        foreach (Assembly assembly in _moduleAssemblies)
        {
            string modulePrefix = assembly.GetName().Name!;
            TestResult result = Types.InAssembly(assembly)
                .That()
                .ResideInNamespaceStartingWith($"{modulePrefix}.Application")
                .ShouldNot()
                .HaveDependencyOnAny(
                    $"{modulePrefix}.Infrastructure",
                    $"{modulePrefix}.Endpoints")
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(
                $"Application layer in {modulePrefix} has forbidden dependencies: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void Modules_Should_Be_Isolated_From_Each_Other()
    {
        foreach (Assembly assembly in _moduleAssemblies)
        {
            string currentModule = assembly.GetName().Name!;
            string[] otherModules = [.. _moduleNames.Where(m => m != currentModule)];

            string[] referencedNames = [.. assembly.GetReferencedAssemblies().Select(a => a.Name!)];
            foreach (string other in otherModules)
            {
                referencedNames.ShouldNotContain(
                    other,
                    $"Module {currentModule} must not reference {other} directly.");
            }

            TestResult result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny(otherModules)
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(
                $"Module {currentModule} has type dependencies on other modules: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void Mobile_Should_Not_Reference_EfCore_Npgsql_Or_Modules()
    {
        string[] forbidden =
        [
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            .. _moduleNames,
        ];

        string[] referencedNames = [.. _mobileAssembly.GetReferencedAssemblies().Select(a => a.Name!)];
        foreach (string target in forbidden)
        {
            referencedNames.Any(r => r.StartsWith(target, StringComparison.Ordinal))
                .ShouldBeFalse($"Dteam.Mobile must not reference {target}.");
        }

        TestResult result = Types.InAssembly(_mobileAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"Dteam.Mobile has forbidden dependencies: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Contracts_Should_Remain_Pure()
    {
        string[] forbidden =
        [
            "Dteam.Shared",
            "Microsoft.EntityFrameworkCore",
            "Microsoft.AspNetCore",
            .. _moduleNames,
        ];

        string[] referencedNames = [.. _contractsAssembly.GetReferencedAssemblies().Select(a => a.Name!)];
        foreach (string target in forbidden)
        {
            referencedNames.Any(r => r.StartsWith(target, StringComparison.Ordinal))
                .ShouldBeFalse($"Dteam.Contracts must not reference {target}.");
        }

        TestResult result = Types.InAssembly(_contractsAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"Dteam.Contracts has forbidden dependencies: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Shared_Should_Not_Depend_On_Modules_Or_Web_Or_EfCore()
    {
        string[] forbidden =
        [
            "Microsoft.EntityFrameworkCore",
            "Microsoft.AspNetCore",
            .. _moduleNames,
        ];

        string[] referencedNames = [.. _sharedAssembly.GetReferencedAssemblies().Select(a => a.Name!)];
        foreach (string target in forbidden)
        {
            referencedNames.Any(r => r.StartsWith(target, StringComparison.Ordinal))
                .ShouldBeFalse($"Dteam.Shared must not reference {target}.");
        }

        TestResult result = Types.InAssembly(_sharedAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"Dteam.Shared has forbidden dependencies: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}
