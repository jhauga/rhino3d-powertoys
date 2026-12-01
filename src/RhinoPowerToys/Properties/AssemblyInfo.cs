using Rhino.PlugIns;
using System.Reflection;
using System.Runtime.InteropServices;

// Shown in Rhino under Options > Plug-ins > RhinoPowerToys > Details.
[assembly: PlugInDescription(DescriptionType.Organization, "John Haugabook")]
[assembly: PlugInDescription(DescriptionType.WebSite, "https://github.com/jhauga/rhino3d-powertoys")]

// Manifest resource name of the embedded plugin icon:
// <RootNamespace>.<FolderPath>.<file> per the EmbeddedResource item in the .csproj.
[assembly: PlugInDescription(DescriptionType.Icon, "RhinoPowerToys.Resources.RhinoPowerToys.ico")]

[assembly: AssemblyTitle("RhinoPowerToys")]
[assembly: AssemblyDescription("Small, separately switchable modules for Rhino 8: old Rhino behavior restored, quality-of-life tools, and other installed plug-ins, all turned on and off from one dashboard.")]
[assembly: AssemblyCompany("John Haugabook")]
[assembly: AssemblyProduct("Rhino Power Toys")]
[assembly: AssemblyCopyright("Copyright 2026 John Haugabook")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]

[assembly: ComVisible(false)]

// ===========================================================================
// THIS GUID IS THE PLUG-IN ID. Minted once for this plugin; never change it
// after release and never copy it into another project. Module authors look
// it up by this value to ask whether their module is turned on.
// ===========================================================================
[assembly: Guid("8c34a4b4-9264-4637-9e3a-0a29aa8c2970")]

// yak spec reads AssemblyInformationalVersion first, then AssemblyVersion.
// Rhino's plug-in manager shows AssemblyVersion.
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyInformationalVersion("1.0.0-alpha.0.0.0")]
