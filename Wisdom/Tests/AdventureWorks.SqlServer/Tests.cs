using ScOWL.Wisdom.Contracts;

[assembly: DoNotParallelize]

/// <summary>The AdventureWorks ontology on SqlServer. The tests are in Contracts.</summary>
[TestClass]
public sealed class Tests : ContractTests;
