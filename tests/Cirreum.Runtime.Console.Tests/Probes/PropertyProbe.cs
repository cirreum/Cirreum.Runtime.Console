namespace Cirreum.Runtime.Console.Tests.Probes;

public sealed class PropertyProbe {
	public required string Name { get; init; }
	public int Retries { get; set; } = 3;
	public List<int> Ids { get; set; } = [7];
	public decimal? Limit { get; set; }
	public TimeSpan Timeout { get; set; }
	public string Computed => this.Name.ToUpperInvariant();
	public object? Opaque { get; set; }
}