using System.Collections.Generic;
namespace Project_SICC.Data

{
    public class Contractor
    {
        public int ID { get; set; }
        // Role designation for the operator's own invoice issuer; not legal status.
        public bool IsIssuer { get; set; }
        // Year-specific user reference limits stored on the issuer profile.
        public string? IssuerLimitsJson { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Company { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        
        // Optional billing details; older contractor records remain valid.
        public string? TaxIdentifier { get; set; }
        public string? BillingAddress { get; set; }
        public string? PostalCode { get; set; }
        public string? City { get; set; }
        public string? Country { get; set; }

        // Navigation property to Contracts
        public List<Contract> Contracts { get; set; } = new();
    }
}
