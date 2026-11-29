namespace CascCtl.Tests;

/// <summary>Console.Error is process-global mutable state; xUnit runs different test classes in
/// parallel by default, so any test class that redirects it must share this collection to avoid
/// racing with another one doing the same thing.</summary>
[CollectionDefinition("ConsoleCapture", DisableParallelization = true)]
public class ConsoleCaptureCollection;
