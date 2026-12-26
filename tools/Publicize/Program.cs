using Mono.Cecil;

// Publicize a .NET assembly: all types, fields, methods, properties and events become public.
if (args.Length < 2)
{
    Console.WriteLine("usage: Publicize <in.dll> <out.dll>");
    return 1;
}

var inPath = args[0];
var outPath = args[1];

var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(inPath))!);
var asm = AssemblyDefinition.ReadAssembly(inPath, new ReaderParameters { AssemblyResolver = resolver });

int count = 0;
foreach (var type in asm.MainModule.Types.SelectMany(AllTypes))
{
    if (type.Name == "<Module>") continue;

    type.Attributes &= ~TypeAttributes.VisibilityMask;
    if (type.IsNested)
        type.Attributes |= TypeAttributes.NestedPublic;
    else
        type.Attributes |= TypeAttributes.Public;
    count++;

    var eventNames = type.Events.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
    foreach (var field in type.Fields)
    {
        if (field.IsCompilerGenerated() || eventNames.Contains(field.Name)) continue;
        field.IsPublic = true;
    }
    foreach (var method in type.Methods)
    {
        if (method.Name.StartsWith("<")) continue;
        method.IsPublic = true;
    }
    foreach (var property in type.Properties)
    {
        if (property.GetMethod != null && !property.GetMethod.Name.StartsWith("<")) property.GetMethod.IsPublic = true;
        if (property.SetMethod != null && !property.SetMethod.Name.StartsWith("<")) property.SetMethod.IsPublic = true;
    }
}

asm.Write(outPath);
Console.WriteLine($"publicized {count} types -> {outPath}");
return 0;

static IEnumerable<TypeDefinition> AllTypes(TypeDefinition t)
{
    yield return t;
    foreach (var n in t.NestedTypes)
        foreach (var x in AllTypes(n))
            yield return x;
}

static class Ext
{
    public static bool IsCompilerGenerated(this FieldDefinition f) => f.Name.StartsWith("<");
}
