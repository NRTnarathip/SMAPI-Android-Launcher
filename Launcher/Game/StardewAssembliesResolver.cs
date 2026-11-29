using Mono.Cecil;

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Launcher;

public class StardewAssembliesResolver : DefaultAssemblyResolver
{
    public static StardewAssembliesResolver Instance { get; } = new();

    public StardewAssembliesResolver() : base()
    {
        this.AddSearchDirectory(GameAssemblyManager.AssembliesDirPath);
    }
}
