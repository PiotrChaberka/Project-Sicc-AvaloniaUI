using System;

namespace Project_SICC.Data;

// Deliberately stores a snapshot rather than a foreign key, preserving history
// even when a contract is deleted. Personal contact details are not logged.
public class ContractAuditEntry
{
    public int ID { get; set; }
    public int ContractID { get; set; }
    public int ContractorID { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string ChangedFields { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
}
