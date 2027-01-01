using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace Project_SICC.Data;

public sealed record IssuerLimitSetting(decimal Amount,string Source);
public sealed record IssuerLimitReference(decimal? Amount,string Source,bool IsCustom,bool IsInvalid=false);

internal static class IssuerLimitRules
{
    internal static IssuerLimitReference Official(int year)=>year switch
    {
        2026=>new(10813.50m,"Official reference: 225% × PLN 4,806 (biznes.gov.pl)",false),
        2027=>new(11137.50m,"Official reference: 225% × PLN 4,950 (gov.pl)",false),
        _=>new(null,"No verified reference for this year.",false)
    };
    internal static IssuerLimitReference Get(string? json,int year)
    {
        try
        {
            var values=Parse(json);
            return values.TryGetValue(year,out var v)?new(v.Amount,v.Source,true):Official(year);
        }
        catch(JsonException){return new(null,"Issuer limit settings could not be read. Repair the saved profile before relying on this limit.",false,true);}
        catch(CatalogValidationException){return new(null,"Issuer limit settings are invalid. Review the saved profile.",false,true);}
    }
    private static Dictionary<int,IssuerLimitSetting> Parse(string? json)
    {
        if(string.IsNullOrWhiteSpace(json))return new();
        var values=JsonSerializer.Deserialize<Dictionary<int,IssuerLimitSetting>>(json)??throw new JsonException();
        foreach(var (year,value) in values)
        {
            if(value is null||!LedgerRules.ValidYear(year)||value.Amount<=0||string.IsNullOrWhiteSpace(value.Source)||value.Source.Length>500)
                throw new JsonException();
            CatalogRules.ValidateMoney(value.Amount,"Quarterly limit");
        }
        return values;
    }
    internal static string Set(string? json,int year,decimal amount,string? source)
    {
        if(!LedgerRules.ValidYear(year))throw new CatalogValidationException("Choose a year between 2000 and 2100.");
        CatalogRules.ValidateMoney(amount,"Quarterly limit");
        if(amount<=0)throw new CatalogValidationException("Quarterly limit must be positive.");
        string label=CatalogRules.Required(source,"a source or explanation",500);
        try{var values=Parse(json);values[year]=new(amount,label);return JsonSerializer.Serialize(values);}
        catch(JsonException){throw new CatalogValidationException("Existing issuer limit settings are unreadable. They have not been overwritten.");}
    }
    internal static string Clear(string? json,int year)
    {
        try{var values=Parse(json);values.Remove(year);return JsonSerializer.Serialize(values);}
        catch(JsonException){throw new CatalogValidationException("Existing issuer limit settings are unreadable. They have not been overwritten.");}
    }
}
