using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Mono.Cecil;

var managedDirectory = args.Length > 0 ? args[0] : throw new ArgumentException("缺少 Managed 目录。");
var outputDirectory = args.Length > 1 ? args[1] : "artifacts/api";
var includeAll = args.Any(item => item == "--all");
int filterPosition = Array.IndexOf(args, "--filter");
Regex filter = filterPosition >= 0 && filterPosition + 1 < args.Length
    ? new Regex(args[filterPosition + 1], RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)) : null;
int assemblyPosition = Array.IndexOf(args, "--assemblies");
Regex assemblyFilter = assemblyPosition >= 0 && assemblyPosition + 1 < args.Length
    ? new Regex(args[assemblyPosition + 1], RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)) : null;
Directory.CreateDirectory(outputDirectory);

var skipPrefixes = new[]
{
    "UnityEngine", "Unity.", "System", "mscorlib", "netstandard", "Mono.",
    "Microsoft.", "JetBrains", "nunit", "Newtonsoft", "0Harmony", "Cecil", "ApiDump"
};

var markdown = new StringBuilder();
var index = new List<object>();
foreach (string file in Directory.GetFiles(managedDirectory, "*.dll").OrderBy(item => item))
{
    string name = Path.GetFileNameWithoutExtension(file);
    if (assemblyFilter != null && !assemblyFilter.IsMatch(name)) continue;
    if (!includeAll && skipPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))) continue;
    try
    {
        using var assembly = AssemblyDefinition.ReadAssembly(file, new ReaderParameters { ReadSymbols = false });
        markdown.AppendLine("## " + assembly.Name.Name).AppendLine();
        var types = new List<object>();
        foreach (var type in EnumerateTypes(assembly.MainModule.Types))
        {
            if (type.Name.StartsWith("<", StringComparison.Ordinal)) continue;
            if (filter != null && !filter.IsMatch(type.FullName)) continue;
            markdown.AppendLine("### " + type.FullName).AppendLine();
            if (type.BaseType != null) markdown.AppendLine("- base `" + FormatType(type.BaseType) + "`");
            var methods = new List<string>();
            foreach (var method in type.Methods)
            {
                if (method.IsSpecialName || method.Name.StartsWith("<", StringComparison.Ordinal)) continue;
                string signature = (method.IsPublic ? "public " : "nonpublic ") + (method.IsStatic ? "static " : "") + FormatType(method.ReturnType) + " " + method.Name + "(" +
                    string.Join(", ", method.Parameters.Select(parameter => FormatType(parameter.ParameterType) + " " + parameter.Name)) + ")";
                methods.Add(signature);
                markdown.AppendLine("- `" + signature + "`");
            }
            var fields = new List<string>();
            foreach (var field in type.Fields)
            {
                if (field.Name.StartsWith("<", StringComparison.Ordinal)) continue;
                string signature = (field.IsPublic ? "public " : "nonpublic ") + (field.IsStatic ? "static " : "") + FormatType(field.FieldType) + " " + field.Name;
                fields.Add(signature);
                markdown.AppendLine("- field `" + signature + "`");
            }
            var properties = new List<string>();
            foreach (var property in type.Properties)
            {
                string signature = FormatType(property.PropertyType) + " " + property.Name + " { " +
                    (property.GetMethod != null ? "get; " : "") + (property.SetMethod != null ? "set; " : "") + "}";
                properties.Add(signature); markdown.AppendLine("- property `" + signature + "`");
            }
            if (methods.Count > 0 || fields.Count > 0 || properties.Count > 0)
                types.Add(new { type = type.FullName, runtimeName = type.FullName.Replace('/', '+'), baseType = type.BaseType?.FullName, methods, fields, properties });
            markdown.AppendLine();
        }
        index.Add(new { assembly = assembly.Name.Name, types });
    }
    catch (Exception ex)
    {
        markdown.AppendLine("## " + name + "（跳过：" + ex.Message + "）").AppendLine();
    }
}

File.WriteAllText(Path.Combine(outputDirectory, "index.md"), markdown.ToString(), new UTF8Encoding(false));
File.WriteAllText(Path.Combine(outputDirectory, "index.json"),
    JsonSerializer.Serialize(index, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
Console.WriteLine("assemblies=" + index.Count + " output=" + outputDirectory);

static IEnumerable<TypeDefinition> EnumerateTypes(IEnumerable<TypeDefinition> types)
{
    foreach (var type in types)
    {
        yield return type;
        foreach (var nested in EnumerateTypes(type.NestedTypes)) yield return nested;
    }
}

static string FormatType(TypeReference type)
{
    if (type == null) return "void";
    if (type is GenericInstanceType generic)
        return generic.ElementType.FullName.Split('`')[0] + "<" + string.Join(",", generic.GenericArguments.Select(FormatType)) + ">";
    return type.FullName.Replace('/', '+');
}
