using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>The invoice lines that become one customs item; collects the sums while the lines are read.</summary>
internal sealed class ItemGroup(HsCode hsCode, CountryCode origin, string federalState)
{
    private readonly List<string> _descriptions = [];
    private readonly List<string> _positions = [];

    public HsCode HsCode { get; } = hsCode;

    public CountryCode Origin { get; } = origin;

    public string FederalState { get; } = federalState;

    public decimal Value { get; private set; }

    public decimal NetMass { get; private set; }

    public decimal Quantity { get; private set; }

    public IReadOnlyList<string> Descriptions => _descriptions;

    public IReadOnlyList<string> Positions => _positions;

    public void Add(string position, string description, decimal value, decimal netMass, decimal quantity)
    {
        // Rounded after every step as in the previous solution, so that the sums are the same to the last digit.
        Value = Math.Round(Value + value, 2, MidpointRounding.AwayFromZero);
        NetMass = Math.Round(NetMass + netMass, 3, MidpointRounding.AwayFromZero);
        Quantity += quantity;
        _positions.Add(position);
        if (description.Length > 0 && !_descriptions.Contains(description, StringComparer.Ordinal))
        {
            _descriptions.Add(description);
        }
    }
}
