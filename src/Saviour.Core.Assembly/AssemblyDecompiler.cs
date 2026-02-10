/// <summary>
/// Handles loading .NET assemblies and decompiling them to C# source code
/// using the ICSharpCode.Decompiler library (ILSpy engine).
/// 
/// This allows us to map crashes to source lines even when PDB files aren't available.
/// </summary>
namespace Saviour.Core.Assembly;

using System.IO;
using ICSharpCode.Decompiler;
using ICSharpCode.Decompiler.CSharp;
using ICSharpCode.Decompiler.TypeSystem;

/// <summary>
/// Loads and decompiles .NET assemblies to C# source code
/// </summary>
public class AssemblyDecompiler
{
    private readonly Dictionary<string, DecompiledAssembly> _cache = new();
    private readonly object _cacheLock = new();

    /// <summary>
    /// Represents a decompiled assembly with source code mappings
    /// </summary>
    public class DecompiledAssembly
    {
        /// <summary>Gets the assembly file path</summary>
        public string AssemblyPath { get; }

        /// <summary>Gets the mapping of methods to their decompiled source code</summary>
        public Dictionary<string, string> MethodSources { get; } = new();

        /// <summary>Gets the decompiled source code for all types</summary>
        public string FullSource { get; set; } = string.Empty;

        /// <summary>Initializes a new instance of the DecompiledAssembly class</summary>
        public DecompiledAssembly(string assemblyPath)
        {
            AssemblyPath = assemblyPath;
        }
    }

    /// <summary>
    /// Loads an assembly from disk and prepares it for decompilation
    /// </summary>
    /// <param name="assemblyPath">Full path to the .dll or .exe file</param>
    /// <returns>A DecompiledAssembly object ready for querying</returns>
    public DecompiledAssembly LoadAssembly(string assemblyPath)
    {
        if (string.IsNullOrWhiteSpace(assemblyPath))
            throw new ArgumentNullException(nameof(assemblyPath));

        if (!File.Exists(assemblyPath))
            throw new FileNotFoundException($"Assembly not found: {assemblyPath}");

        lock (_cacheLock)
        {
            // Return cached result if already loaded
            if (_cache.TryGetValue(assemblyPath, out var cached))
                return cached;

            var decompiled = new DecompiledAssembly(assemblyPath);

            try
            {
                // Load the assembly using ICSharpCode.Decompiler
                var resolveSettings = new DecompilerSettings();
                var decompiler = new CSharpDecompiler(assemblyPath, resolveSettings);

                // Get all types from the assembly
                var allTypes = decompiler.TypeSystem.GetAllTypeDefinitions();

                // Decompile each type
                foreach (var type in allTypes)
                {
                    try
                    {
                        var typeFullName = type.FullTypeName.ToString();
                        var syntaxTree = decompiler.DecompileType(type.FullTypeName);
                        // Convert SyntaxTree to string by generating code from it
                        var sourceCode = syntaxTree.ToString();
                        decompiled.MethodSources[typeFullName] = sourceCode;
                    }
                    catch
                    {
                        // Continue on decompilation errors for individual types
                    }
                }

                _cache[assemblyPath] = decompiled;
                return decompiled;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to decompile assembly '{assemblyPath}': {ex.Message}", ex);
            }
        }
    }

    /// <summary>
    /// Retrieves decompiled source code for a specific class
    /// </summary>
    /// <param name="assemblyPath">Full path to the assembly</param>
    /// <param name="fullyQualifiedClassName">Fully qualified class name (e.g., "MyApp.Services.UserService")</param>
    /// <returns>The decompiled C# source code, or null if not found</returns>
    public string? GetClassSource(string assemblyPath, string fullyQualifiedClassName)
    {
        var assembly = LoadAssembly(assemblyPath);
        assembly.MethodSources.TryGetValue(fullyQualifiedClassName, out var source);
        return source;
    }

    /// <summary>
    /// Finds the approximate source code line closest to the crash location
    /// by analyzing the decompiled code
    /// </summary>
    /// <param name="assemblyPath">Full path to the assembly</param>
    /// <param name="fullyQualifiedClassName">Fully qualified class name</param>
    /// <param name="methodName">Method name where crash occurred</param>
    /// <param name="ilOffset">IL offset in the method (optional)</param>
    /// <returns>A CrashSourceLine object with the best match</returns>
    public CrashSourceLine? FindSourceLine(string assemblyPath, string fullyQualifiedClassName, 
                                          string methodName, int ilOffset = 0)
    {
        var classSource = GetClassSource(assemblyPath, fullyQualifiedClassName);
        if (string.IsNullOrEmpty(classSource))
            return null;

        // Find the method in the decompiled source
        var methodPattern = $@"\b{Regex.Escape(methodName)}\s*\(";
        var lines = classSource.Split(new[] { Environment.NewLine }, StringSplitOptions.None);

        for (int i = 0; i < lines.Length; i++)
        {
            if (Regex.IsMatch(lines[i], methodPattern))
            {
                // Found the method signature; return the location
                return new CrashSourceLine
                {
                    LineNumber = i + 1, // 1-based line numbering
                    SourceCode = classSource,
                    MethodName = methodName,
                    ClassName = fullyQualifiedClassName
                };
            }
        }

        return null;
    }

    /// <summary>
    /// Clears the decompilation cache to free memory
    /// </summary>
    public void ClearCache()
    {
        lock (_cacheLock)
        {
            _cache.Clear();
        }
    }
}

/// <summary>
/// Represents a source code line where a crash occurred
/// </summary>
public class CrashSourceLine
{
    /// <summary>Gets or sets the line number (1-based)</summary>
    public int LineNumber { get; set; }

    /// <summary>Gets or sets the full decompiled source code</summary>
    public string SourceCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the method name</summary>
    public string MethodName { get; set; } = string.Empty;

    /// <summary>Gets or sets the fully qualified class name</summary>
    public string ClassName { get; set; } = string.Empty;

    /// <summary>
    /// Gets a snippet of source code around the crash location (context)
    /// </summary>
    /// <param name="contextLines">Number of lines before/after to include</param>
    /// <returns>A snippet of source code with context</returns>
    public string GetCodeSnippet(int contextLines = 3)
    {
        var lines = SourceCode.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
        var startLine = Math.Max(0, LineNumber - contextLines - 1);
        var endLine = Math.Min(lines.Length, LineNumber + contextLines);

        var snippet = new StringBuilder();
        for (int i = startLine; i < endLine; i++)
        {
            var prefix = (i + 1 == LineNumber) ? ">>> " : "    ";
            snippet.AppendLine($"{prefix}{i + 1:D4}: {lines[i]}");
        }

        return snippet.ToString();
    }
}
