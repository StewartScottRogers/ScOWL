using ScOWL.Wisdom.Contracts;

[assembly: DoNotParallelize]

/// <summary>The Contoso ontology on Sqlite. The tests are in Contracts.</summary>
[TestClass]
public sealed class Tests : ContractTests;
