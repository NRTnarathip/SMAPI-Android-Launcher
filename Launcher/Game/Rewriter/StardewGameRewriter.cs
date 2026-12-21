using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System.IO;
using Android.App;

namespace Launcher.Game.Rewriter;

internal static class StardewGameRewriter
{
    const string GameMainActivity = "StardewValley.MainActivity";

    public static TypeReference FindType(ModuleDefinition moduleDefinition, Type type)
    {
        return moduleDefinition.Types.First(t => t.FullName == type.FullName);
    }
    public static ReaderParameters MonoCecilReaderConfig = new()
    {
        AssemblyResolver = StardewAssembliesResolver.Instance,
    };
    public static ModuleDefinition ReadModule(Stream stream)
    {
        return ModuleDefinition.ReadModule(stream, MonoCecilReaderConfig);
    }
    public static AssemblyDefinition ReadAssembly(Stream stream)
    {
        return AssemblyDefinition.ReadAssembly(stream, MonoCecilReaderConfig);
    }
    public static void Rewrite(AssemblyDefinition assemblyDefinition)
    {
        try
        {
            StardewRewriterTool.Init(assemblyDefinition);
            var stardewModule = assemblyDefinition.MainModule;
            var hostType = typeof(SMAPIActivity);
            var hostTypeRef = stardewModule.ImportReference(hostType);
            var instanceGetter = stardewModule.ImportReference(
                hostType.GetProperty(nameof(SMAPIActivity.Instance)).GetGetMethod());

            var mainActivityTypeDef = stardewModule.Types.FirstOrDefault(t => t.FullName == GameMainActivity)
                ?? throw new InvalidOperationException(GameMainActivity + " not found");
            if (mainActivityTypeDef.Fields.FirstOrDefault(f => f.Name == "instance") is null)
                throw new InvalidOperationException(GameMainActivity + ".instance not found");

            int instanceSites = 0;
            int memberSites = 0;
            int localSites = 0;
            foreach (var type in stardewModule.GetTypes())
            {
                if (IsGameMainActivityType(type.FullName)) continue;
                foreach (var method in type.Methods)
                {
                    if (!method.HasBody) continue;
                    foreach (var variable in method.Body.Variables)
                    {
                        if (variable.VariableType.FullName == GameMainActivity)
                        {
                            variable.VariableType = hostTypeRef;
                            localSites++;
                        }
                    }
                    foreach (var instruction in method.Body.Instructions)
                    {
                        if (instruction.Operand is FieldReference field
                            && field.DeclaringType.FullName == GameMainActivity)
                        {
                            if (field.Name == "instance")
                            {
                                if (instruction.OpCode != OpCodes.Ldsfld)
                                    throw new InvalidOperationException(
                                        $"Unsupported MainActivity.instance access '{instruction.OpCode}' in {type.FullName}::{method.Name}");
                                instruction.OpCode = OpCodes.Call;
                                instruction.Operand = instanceGetter;
                                instanceSites++;
                                continue;
                            }
                            var hostField = hostType.GetField(field.Name, BindingFlags.Instance | BindingFlags.Public)
                                ?? throw new InvalidOperationException(
                                    $"SMAPIActivity is missing host field {field.FieldType.FullName} {field.Name} (referenced by {type.FullName}::{method.Name})");
                            if (hostField.FieldType.FullName != field.FieldType.FullName)
                                throw new InvalidOperationException(
                                    $"SMAPIActivity.{field.Name} type mismatch: {hostField.FieldType.FullName} != {field.FieldType.FullName}");
                            instruction.Operand = stardewModule.ImportReference(hostField);
                            memberSites++;
                        }
                        else if (instruction.Operand is MethodReference call
                            && call.DeclaringType.FullName == GameMainActivity)
                        {
                            if (!call.HasThis)
                                throw new InvalidOperationException(
                                    $"Unexpected static MainActivity method {call.FullName} in {type.FullName}::{method.Name}");
                            var hostMethod = FindHostMethod(hostType, call)
                                ?? throw new InvalidOperationException(
                                    $"SMAPIActivity is missing host method {call.FullName} (referenced by {type.FullName}::{method.Name})");
                            instruction.Operand = stardewModule.ImportReference(hostMethod);
                            memberSites++;
                        }
                        else if (instruction.Operand is TypeReference typeRef
                            && ReferencesMainActivity(typeRef))
                        {
                            throw new InvalidOperationException(
                                $"Unsupported MainActivity type operand '{instruction.OpCode} {typeRef.FullName}' in {type.FullName}::{method.Name}");
                        }
                    }
                }
            }

            Validate(assemblyDefinition);
            TaskTool.NewLine($"Rewrote MainActivity host access -> SMAPIActivity: instance={instanceSites}, members={memberSites}, locals={localSites}");
            Console.WriteLine("done Rewrite assembly: " + assemblyDefinition.FullName);
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            ErrorDialogTool.Show(ex);
            // do not save a partially rewritten assembly
            throw;
        }
    }

    internal static void Validate(AssemblyDefinition assemblyDefinition)
    {
        var module = assemblyDefinition.MainModule;
        var mainActivity = module.Types.FirstOrDefault(t => t.FullName == GameMainActivity)
            ?? throw new InvalidOperationException(GameMainActivity + " not found");
        var instanceField = mainActivity.Fields.FirstOrDefault(f => f.Name == "instance")
            ?? throw new InvalidOperationException(GameMainActivity + ".instance not found");
        if (instanceField.FieldType.FullName != GameMainActivity)
            throw new InvalidOperationException(
                $"MainActivity.instance type changed to {instanceField.FieldType.FullName}; expected {GameMainActivity}");

        var errors = new List<string>();
        foreach (var type in module.GetTypes())
        {
            if (IsGameMainActivityType(type.FullName)) continue;
            if (ReferencesMainActivity(type.BaseType))
                errors.Add($"type {type.FullName} inherits MainActivity");
            foreach (var iface in type.Interfaces)
            {
                if (ReferencesMainActivity(iface.InterfaceType))
                    errors.Add($"type {type.FullName} implements {iface.InterfaceType.FullName}");
            }
            foreach (var field in type.Fields)
            {
                if (ReferencesMainActivity(field.FieldType))
                    errors.Add($"field {type.FullName}::{field.Name} has type {field.FieldType.FullName}");
            }
            foreach (var property in type.Properties)
            {
                if (ReferencesMainActivity(property.PropertyType))
                    errors.Add($"property {type.FullName}::{property.Name} has type {property.PropertyType.FullName}");
            }
            foreach (var method in type.Methods)
            {
                if (ReferencesMainActivity(method.ReturnType))
                    errors.Add($"method {type.FullName}::{method.Name} returns {method.ReturnType.FullName}");
                foreach (var parameter in method.Parameters)
                {
                    if (ReferencesMainActivity(parameter.ParameterType))
                        errors.Add($"parameter {type.FullName}::{method.Name}.{parameter.Name} has type {parameter.ParameterType.FullName}");
                }
                if (!method.HasBody) continue;
                foreach (var variable in method.Body.Variables)
                {
                    if (ReferencesMainActivity(variable.VariableType))
                        errors.Add($"local in {type.FullName}::{method.Name} has type {variable.VariableType.FullName}");
                }
                foreach (var instruction in method.Body.Instructions)
                {
                    if (instruction.Operand is FieldReference fieldRef)
                    {
                        if (fieldRef.DeclaringType.FullName == GameMainActivity)
                            errors.Add($"field ref {fieldRef.FullName} in {type.FullName}::{method.Name}");
                        else if (ReferencesMainActivity(fieldRef.FieldType))
                            errors.Add($"field ref {fieldRef.FullName} has MainActivity type in {type.FullName}::{method.Name}");
                    }
                    else if (instruction.Operand is MethodReference methodRef)
                    {
                        if (methodRef.DeclaringType.FullName == GameMainActivity)
                            errors.Add($"method ref {methodRef.FullName} in {type.FullName}::{method.Name}");
                        else if (ReferencesMainActivity(methodRef.ReturnType)
                            || methodRef.Parameters.Any(p => ReferencesMainActivity(p.ParameterType)))
                            errors.Add($"method ref {methodRef.FullName} has MainActivity type in {type.FullName}::{method.Name}");
                    }
                    else if (instruction.Operand is TypeReference typeRef && ReferencesMainActivity(typeRef))
                    {
                        errors.Add($"type operand {typeRef.FullName} ({instruction.OpCode}) in {type.FullName}::{method.Name}");
                    }
                }
            }
        }
        if (errors.Count > 0)
        {
            var detail = string.Join("\n - ", errors.Distinct().Take(20));
            throw new InvalidOperationException(
                $"StardewValley.dll still references MainActivity outside its own type:\n - {detail}");
        }
    }

    static bool IsGameMainActivityType(string fullName)
    {
        return fullName == GameMainActivity
            || fullName.StartsWith(GameMainActivity + "/", StringComparison.Ordinal);
    }

    static bool ReferencesMainActivity(TypeReference typeRef)
    {
        if (typeRef is null) return false;
        if (typeRef.FullName == GameMainActivity) return true;
        if (typeRef is GenericInstanceType generic)
            return ReferencesMainActivity(generic.ElementType)
                || generic.GenericArguments.Any(ReferencesMainActivity);
        if (typeRef is TypeSpecification spec)
            return ReferencesMainActivity(spec.ElementType);
        return false;
    }

    static MethodInfo FindHostMethod(Type hostType, MethodReference call)
    {
        var candidates = hostType.GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(m => m.Name == call.Name
                && m.ReturnType.FullName == call.ReturnType.FullName
                && m.GetParameters().Select(p => p.ParameterType.FullName)
                    .SequenceEqual(call.Parameters.Select(p => p.ParameterType.FullName)))
            .ToArray();
        return candidates.Length == 1 ? candidates[0] : null;
    }
}
