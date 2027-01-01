namespace Project_SICC.Data;

public class Client
{
    public int Id { get; set; } // Primary Key
    public bool IsBusiness { get; set; }
    public string? CompanyName { get; set; }
    public string? TaxIdentifier { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string DisplayName => IsBusiness ? CompanyName ?? "Business client" : (Name + " " + Surname).Trim();
    public string Name { get; set; } = string.Empty;
    public string Surname { get; set; } = string.Empty;
    public string PESEL { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string? BillingAddress { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string InvoiceAddress => string.IsNullOrWhiteSpace(BillingAddress) ? Address : BillingAddress;
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string ContactName => (Name + " " + Surname).Trim();
    public string CompanyType { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public decimal Tax { get; set; }
}