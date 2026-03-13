// This file exists solely to make the compiler-generated Program class
// (from top-level statements in Program.cs) visible to the integration test
// assembly via WebApplicationFactory<Program>.
//
// The [assembly: InternalsVisibleTo] attribute grants the test project access
// to internal types without requiring a public partial class declaration.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Vectra.Tests.Integration")]
