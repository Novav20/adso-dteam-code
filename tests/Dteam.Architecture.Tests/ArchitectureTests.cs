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
    private static readonly Assembly _uiAssembly = Assembly.Load("Dteam.Ui");
    private static readonly Assembly _webAssembly = Assembly.Load("Dteam.Web");
    private static readonly Assembly _mobileAssembly = Assembly.Load("Dteam.Mobile");

    private static void AssertNoAssemblyOrTypeDependencies(
        Assembly assembly,
        string assemblyLabel,
        string[] forbiddenPrefixes)
    {
        string[] referencedNames = [.. assembly.GetReferencedAssemblies().Select(a => a.Name!)];
        foreach (string target in forbiddenPrefixes)
        {
            referencedNames.Any(r => r.StartsWith(target, StringComparison.Ordinal))
                .ShouldBeFalse($"{assemblyLabel} must not reference {target}.");
        }

        TestResult result = Types.InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny(forbiddenPrefixes)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"{assemblyLabel} has forbidden dependencies: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Domain_Should_Not_Depend_On_Application_Infrastructure_Endpoints_Or_Frameworks()
    {
        string[] frameworks =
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
                $"{modulePrefix}.Application",
                $"{modulePrefix}.Infrastructure",
                $"{modulePrefix}.Endpoints",
                .. frameworks,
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
    public void Application_Should_Not_Depend_On_Infrastructure_Endpoints_Or_Frameworks()
    {
        string[] frameworks =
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
                .. frameworks,
            ];

            TestResult result = Types.InAssembly(assembly)
                .That()
                .ResideInNamespaceStartingWith($"{modulePrefix}.Application")
                .ShouldNot()
                .HaveDependencyOnAny(allForbidden)
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(
                $"Application layer in {modulePrefix} has forbidden dependencies: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void Module_Domain_And_Infrastructure_Should_Not_Be_Public()
    {
        foreach (Assembly assembly in _moduleAssemblies)
        {
            string modulePrefix = assembly.GetName().Name!;
            TestResult result = Types.InAssembly(assembly)
                .That()
                .ResideInNamespaceStartingWith($"{modulePrefix}.Domain")
                .Or()
                .ResideInNamespaceStartingWith($"{modulePrefix}.Infrastructure")
                .And()
                .DoNotResideInNamespaceStartingWith($"{modulePrefix}.Infrastructure.Migrations")
                .Should()
                .NotBePublic()
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(
                $"Internal encapsulation violated in {modulePrefix}: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void Modules_Should_Be_Isolated_From_Each_Other()
    {
        foreach (Assembly assembly in _moduleAssemblies)
        {
            string currentModule = assembly.GetName().Name!;
            string[] otherModules = [.. _moduleNames.Where(m => m != currentModule)];
            AssertNoAssemblyOrTypeDependencies(assembly, currentModule, otherModules);
        }
    }

    [Fact]
    public void Mobile_Should_Not_Depend_On_Server_Modules_Or_EfCore()
    {
        string[] forbidden =
        [
            "Dteam.Shared",
            "Dteam.Api",
            "Dteam.Web",
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            .. _moduleNames,
        ];

        AssertNoAssemblyOrTypeDependencies(_mobileAssembly, "Dteam.Mobile", forbidden);
    }

    [Fact]
    public void Ui_Should_Only_Depend_On_Contracts()
    {
        string[] forbidden =
        [
            "Dteam.Shared",
            "Dteam.Api",
            "Dteam.Web",
            "Dteam.Mobile",
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            .. _moduleNames,
        ];

        AssertNoAssemblyOrTypeDependencies(_uiAssembly, "Dteam.Ui", forbidden);
    }

    [Fact]
    public void Web_Should_Not_Depend_On_Modules_Api_Shared_Or_EfCore()
    {
        string[] forbidden =
        [
            "Dteam.Shared",
            "Dteam.Api",
            "Dteam.Mobile",
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            .. _moduleNames,
        ];

        AssertNoAssemblyOrTypeDependencies(_webAssembly, "Dteam.Web", forbidden);
    }

    [Fact]
    public void Contracts_Should_Remain_Pure()
    {
        string[] forbidden =
        [
            "Dteam.Shared",
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            "Microsoft.AspNetCore",
            .. _moduleNames,
        ];

        AssertNoAssemblyOrTypeDependencies(_contractsAssembly, "Dteam.Contracts", forbidden);
    }

    [Fact]
    public void Shared_Should_Not_Depend_On_Modules_Or_Clients_And_Kernel_Should_Remain_Pure()
    {
        string[] forbiddenAssemblies =
        [
            "Dteam.Api",
            "Dteam.Web",
            "Dteam.Mobile",
            "Dteam.Ui",
            .. _moduleNames,
        ];

        AssertNoAssemblyOrTypeDependencies(_sharedAssembly, "Dteam.Shared", forbiddenAssemblies);

        TestResult kernelAndResults = Types.InAssembly(_sharedAssembly)
            .That()
            .ResideInNamespaceStartingWith("Dteam.Shared.Kernel")
            .Or()
            .ResideInNamespaceStartingWith("Dteam.Shared.Results")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "Npgsql",
                "Microsoft.AspNetCore")
            .GetResult();

        kernelAndResults.IsSuccessful.ShouldBeTrue(
            $"Dteam.Shared.Kernel/Results must not depend on persistence/web frameworks: {string.Join(", ", kernelAndResults.FailingTypeNames ?? [])}");
    }
}
