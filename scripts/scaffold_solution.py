#!/usr/bin/env python3
"""Deterministic .NET 10 solution scaffold for adso-dteam-code (Dteam.sln).

Generates the physical solution structure and project references defined in
adso-dteam-docs/architecture/DT-ARQ-TECH-001.md using the `dotnet` CLI.
"""

from __future__ import annotations

import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

MODULES = (
    "Dteam.Taxonomy",
    "Dteam.Maintenance",
    "Dteam.Inventory",
    "Dteam.Visualization",
    "Dteam.Administration",
)

MODULE_SUBFOLDERS = ("Domain", "Application", "Infrastructure", "Endpoints")


def run(cmd: list[str], cwd: Path = ROOT) -> None:
    print(f"+ {' '.join(cmd)}")
    subprocess.run(cmd, cwd=str(cwd), check=True)


def create_project(template: str, rel_dir: str, name: str) -> Path:
    proj_dir = ROOT / rel_dir
    proj_dir.mkdir(parents=True, exist_ok=True)
    csproj = proj_dir / f"{name}.csproj"
    if not csproj.exists():
        run(["dotnet", "new", template, "-n", name, "-o", str(proj_dir), "--no-restore"])
        class1 = proj_dir / "Class1.cs"
        if class1.exists():
            class1.unlink()
    return csproj


def add_ref(proj: Path, target: Path) -> None:
    if target.name in proj.read_text(encoding="utf-8", errors="replace"):
        return
    run(["dotnet", "add", str(proj), "reference", str(target)])


def add_pkg(proj: Path, package: str) -> None:
    if f'Include="{package}"' in proj.read_text(encoding="utf-8", errors="replace"):
        return
    run(["dotnet", "add", str(proj), "package", package, "--no-restore"])


def main() -> int:
    sln_path = ROOT / "Dteam.slnx"
    if not sln_path.exists():
        run(["dotnet", "new", "sln", "-n", "Dteam", "-o", str(ROOT), "--format", "slnx"])

    # 1. Core shared & host projects
    service_defaults = create_project("classlib", "src/Dteam.ServiceDefaults", "Dteam.ServiceDefaults")
    app_host = create_project("console", "src/Dteam.AppHost", "Dteam.AppHost")
    contracts = create_project("classlib", "src/Dteam.Contracts", "Dteam.Contracts")
    shared = create_project("classlib", "src/Dteam.Shared", "Dteam.Shared")
    ui = create_project("razorclasslib", "src/Dteam.Ui", "Dteam.Ui")
    api = create_project("webapi", "src/Dteam.Api", "Dteam.Api")
    web = create_project("blazor", "src/Dteam.Web", "Dteam.Web")
    mobile = create_project("classlib", "src/Dteam.Mobile", "Dteam.Mobile")

    # 2. Modular Monolith bounded contexts
    module_projs: dict[str, Path] = {}
    for mod in MODULES:
        proj = create_project("classlib", f"src/Modules/{mod}", mod)
        module_projs[mod] = proj
        for sub in MODULE_SUBFOLDERS:
            sub_dir = ROOT / "src" / "Modules" / mod / sub
            sub_dir.mkdir(parents=True, exist_ok=True)
            gitkeep = sub_dir / ".gitkeep"
            if not gitkeep.exists():
                gitkeep.write_text("", encoding="utf-8")

    # 3. Test projects & module subfolders
    domain_tests = create_project("xunit", "tests/Dteam.Domain.Tests", "Dteam.Domain.Tests")
    arch_tests = create_project("xunit", "tests/Dteam.Architecture.Tests", "Dteam.Architecture.Tests")
    integ_tests = create_project("xunit", "tests/Dteam.Integration.Tests", "Dteam.Integration.Tests")
    accept_tests = create_project("xunit", "tests/Dteam.Acceptance.Tests", "Dteam.Acceptance.Tests")

    for test_root in ("Dteam.Domain.Tests", "Dteam.Integration.Tests", "Dteam.Acceptance.Tests"):
        for mod in ("Taxonomy", "Maintenance", "Inventory", "Visualization", "Administration"):
            sub_dir = ROOT / "tests" / test_root / mod
            sub_dir.mkdir(parents=True, exist_ok=True)
            gitkeep = sub_dir / ".gitkeep"
            if not gitkeep.exists():
                gitkeep.write_text("", encoding="utf-8")

    all_projects = [
        service_defaults,
        app_host,
        contracts,
        shared,
        ui,
        api,
        web,
        mobile,
        *module_projs.values(),
        domain_tests,
        arch_tests,
        integ_tests,
        accept_tests,
    ]

    # Add missing projects to Dteam.slnx (idempotent)
    sln_text = sln_path.read_text(encoding="utf-8") if sln_path.exists() else ""
    missing_projects = [str(p) for p in all_projects if p.name not in sln_text]
    if missing_projects:
        run(["dotnet", "sln", str(sln_path), "add", *missing_projects])

    # 4. Project references per DT-ARQ-TECH-001.md dependency diagram
    add_ref(app_host, api)
    add_ref(app_host, web)

    add_ref(web, ui)
    add_ref(web, contracts)
    add_ref(web, service_defaults)

    add_ref(mobile, ui)
    add_ref(mobile, contracts)

    add_ref(ui, contracts)

    add_ref(api, service_defaults)
    add_ref(api, shared)
    for mod_proj in module_projs.values():
        add_ref(api, mod_proj)
        add_ref(mod_proj, shared)
        add_ref(mod_proj, contracts)

    # Test project references
    for mod_proj in module_projs.values():
        add_ref(domain_tests, mod_proj)
        add_ref(arch_tests, mod_proj)

    for p in (api, web, mobile, ui, shared, contracts):
        add_ref(arch_tests, p)

    add_ref(integ_tests, api)
    add_ref(integ_tests, shared)
    add_ref(integ_tests, contracts)

    add_ref(accept_tests, contracts)

    # 5. Safe NuGet packages for test projects (xUnit + Shouldly + NetArchTest.Rules)
    for test_proj in (domain_tests, arch_tests, integ_tests, accept_tests):
        add_pkg(test_proj, "Shouldly")
    add_pkg(arch_tests, "NetArchTest.Rules")
    add_pkg(accept_tests, "Reqnroll.xUnit")

    print("Scaffold complete.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
