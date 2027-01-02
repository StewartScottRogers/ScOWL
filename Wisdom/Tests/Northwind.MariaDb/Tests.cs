using ScOWL.Wisdom.Contracts;

[assembly: DoNotParallelize]

/// <summary>The Northwind ontology on MariaDb. The tests are in Contracts.</summary>
[TestClass]
public sealed class Tests : ContractTests;
