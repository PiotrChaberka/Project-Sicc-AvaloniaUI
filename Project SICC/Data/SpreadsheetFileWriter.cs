using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using static Project_SICC.ViewModels.SpreadsheetExportViewModel;

namespace Project_SICC.Data;

internal static class SpreadsheetFileWriter
{
    private const string SheetNs="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string OfficeRelNs="http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static Task WriteAsync(string path, Dataset dataset, int[] columns, Row[] rows, bool csv, char delimiter,
        bool overwrite, CancellationToken ct) => Task.Run(() =>
    {
        if(columns.Length==0 || rows.Length==0) throw new InvalidOperationException("No rows or columns selected.");
        if(columns.Any(i=>i<0 || i>=dataset.Fields.Length) || columns.Distinct().Count()!=columns.Length)
            throw new InvalidOperationException("Invalid column selection.");
        if(csv && delimiter is not (';' or ',')) throw new ArgumentException("Unsupported CSV delimiter.");
        string expected=csv?".csv":".xlsx";
        if(!string.Equals(Path.GetExtension(path),expected,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("File extension must match the selected format.");
        string destination=Path.GetFullPath(path);
        string directory=Path.GetDirectoryName(destination) ?? throw new IOException("Missing destination directory.");
        string temp=Path.Combine(directory,$".sicc-export-{Guid.NewGuid():N}.tmp");
        try
        {
            ct.ThrowIfCancellationRequested();
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                if(csv) WriteCsv(output,dataset,columns,rows,delimiter,ct);
                else WriteXlsx(output,dataset,columns,rows,ct);
                output.Flush(true);
            }
            ct.ThrowIfCancellationRequested();
            File.Move(temp,destination,overwrite);
        }
        finally
        {
            if(File.Exists(temp)) { try { File.Delete(temp); } catch(IOException) {} catch(UnauthorizedAccessException) {} }
        }
    },ct);

    private static void WriteCsv(Stream output, Dataset dataset, int[] columns, Row[] rows, char delimiter,CancellationToken ct)
    {
        CultureInfo numberCulture=delimiter==';'?CultureInfo.GetCultureInfo("pl-PL"):CultureInfo.InvariantCulture;
        using var writer=new StreamWriter(output,new UTF8Encoding(true),4096,leaveOpen:true);
        writer.NewLine="\r\n";
        writer.WriteLine(string.Join(delimiter,columns.Select(i=>EscapeCsv(dataset.Fields[i].Label,delimiter))));
        foreach(var row in rows)
        {
            ct.ThrowIfCancellationRequested();
            writer.WriteLine(string.Join(delimiter,columns.Select(i=>
            {
                var value=row.Values[i];
                string text=value switch {
                    null=>"",
                    DateTime date=>date.ToString(dataset.Fields[i].Label=="Occurred at"?"yyyy-MM-dd HH:mm:ss":"yyyy-MM-dd",CultureInfo.InvariantCulture),
                    decimal amount=>amount.ToString("0.00",numberCulture),
                    int id=>id.ToString(CultureInfo.InvariantCulture),
                    string s=>ProtectCsvText(s),
                    _=>ProtectCsvText(Convert.ToString(value,CultureInfo.InvariantCulture)??"")
                };
                return EscapeCsv(text,delimiter);
            })));
        }
    }

    // Quoting alone does not inhibit spreadsheet formula interpretation.
    private static string ProtectCsvText(string text)
    {
        if(text.Length==0) return text;
        var trimmed=text.TrimStart();
        bool formula=trimmed.Length>0 && (trimmed[0] is '=' or '+' or '-' or '@' or '\uFF1D' or '\uFF0B' or '\uFF0D' or '\uFF20');
        return formula || text[0] is '\t' or '\r' or '\n' ? "'"+text : text;
    }

    private static string EscapeCsv(string value,char delimiter) =>
        value.IndexOfAny(new[]{delimiter,'"','\r','\n'})>=0 ? "\""+value.Replace("\"","\"\"")+"\"" : value;

    private static void WriteXlsx(Stream output,Dataset dataset,int[] columns,Row[] rows,CancellationToken ct)
    {
        if(rows.Length>1_048_575 || columns.Length>16_384)
            throw new InvalidOperationException("The selected dataset exceeds Excel worksheet limits. Apply filters or choose CSV.");
        using var zip=new ZipArchive(output,ZipArchiveMode.Create,leaveOpen:true);
        AddText(zip,"[Content_Types].xml","""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
              <Default Extension="xml" ContentType="application/xml"/>
              <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
              <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
              <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
            </Types>
            """);
        AddText(zip,"_rels/.rels","""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
            </Relationships>
            """);
        AddText(zip,"xl/_rels/workbook.xml.rels","""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
              <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
            </Relationships>
            """);
        AddText(zip,"xl/styles.xml","""
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <numFmts count="3"><numFmt numFmtId="164" formatCode="yyyy-mm-dd"/><numFmt numFmtId="165" formatCode="yyyy-mm-dd hh:mm:ss"/><numFmt numFmtId="166" formatCode="0.00"/></numFmts>
              <fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><color rgb="FFFFFFFF"/><sz val="11"/><name val="Calibri"/></font></fonts>
              <fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FF343B45"/><bgColor indexed="64"/></patternFill></fill></fills>
              <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
              <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
              <cellXfs count="5">
                <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
                <xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
                <xf numFmtId="165" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
                <xf numFmtId="166" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
                <xf numFmtId="0" fontId="1" fillId="2" borderId="0" xfId="0" applyFont="1" applyFill="1"/>
              </cellXfs>
              <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
            </styleSheet>
            """);
        using(var xml=Xml(zip,"xl/workbook.xml"))
        {
            xml.WriteStartDocument();
            xml.WriteStartElement("workbook",SheetNs); xml.WriteStartElement("sheets",SheetNs);
            xml.WriteStartElement("sheet",SheetNs); xml.WriteAttributeString("name",dataset.Name); xml.WriteAttributeString("sheetId","1");
            xml.WriteAttributeString("r","id",OfficeRelNs,"rId1");xml.WriteEndElement();xml.WriteEndElement();xml.WriteEndElement();
        }
        using(var xml=Xml(zip,"xl/worksheets/sheet1.xml"))
        {
            xml.WriteStartDocument();
            xml.WriteStartElement("worksheet",SheetNs);
            string last=ColumnName(columns.Length-1);
            xml.WriteStartElement("dimension",SheetNs);xml.WriteAttributeString("ref",$"A1:{last}{rows.Length+1}");xml.WriteEndElement();
            xml.WriteStartElement("sheetViews",SheetNs);xml.WriteStartElement("sheetView",SheetNs);xml.WriteAttributeString("workbookViewId","0");
            xml.WriteStartElement("pane",SheetNs);xml.WriteAttributeString("ySplit","1");xml.WriteAttributeString("topLeftCell","A2");xml.WriteAttributeString("activePane","bottomLeft");xml.WriteAttributeString("state","frozen");xml.WriteEndElement();
            xml.WriteEndElement();xml.WriteEndElement();
            xml.WriteStartElement("cols",SheetNs);
            for(int c=0;c<columns.Length;c++)
            {
                xml.WriteStartElement("col",SheetNs);xml.WriteAttributeString("min",(c+1).ToString(CultureInfo.InvariantCulture));xml.WriteAttributeString("max",(c+1).ToString(CultureInfo.InvariantCulture));
                xml.WriteAttributeString("width",Math.Max(12,dataset.Fields[columns[c]].Width/7.0).ToString("0.0",CultureInfo.InvariantCulture));xml.WriteAttributeString("customWidth","1");xml.WriteEndElement();
            }
            xml.WriteEndElement();xml.WriteStartElement("sheetData",SheetNs);
            xml.WriteStartElement("row",SheetNs);xml.WriteAttributeString("r","1");
            for(int c=0;c<columns.Length;c++) WriteCell(xml,c,1,dataset.Fields[columns[c]].Label,4);
            xml.WriteEndElement();
            for(int i=0;i<rows.Length;i++)
            {
                ct.ThrowIfCancellationRequested();
                int r=i+2;xml.WriteStartElement("row",SheetNs);xml.WriteAttributeString("r",r.ToString(CultureInfo.InvariantCulture));
                for(int c=0;c<columns.Length;c++)
                {
                    int field=columns[c];object? value=rows[i].Values[field];
                    int style=value switch{DateTime=>dataset.Fields[field].Label=="Occurred at"?2:1,decimal=>3,_=>0};
                    WriteCell(xml,c,r,value,style);
                }
                xml.WriteEndElement();
            }
            xml.WriteEndElement();xml.WriteStartElement("autoFilter",SheetNs);xml.WriteAttributeString("ref",$"A1:{last}{rows.Length+1}");xml.WriteEndElement();
            xml.WriteEndElement();
        }
    }

    private static void AddText(ZipArchive zip,string name,string text)
    {
        using var stream=zip.CreateEntry(name,CompressionLevel.Optimal).Open();
        using var writer=new StreamWriter(stream,new UTF8Encoding(false));writer.Write(text);
    }
    private static XmlWriter Xml(ZipArchive zip,string name)=>XmlWriter.Create(zip.CreateEntry(name,CompressionLevel.Optimal).Open(),
        new XmlWriterSettings{Encoding=new UTF8Encoding(false),CloseOutput=true,NewLineHandling=NewLineHandling.Entitize});
    private static string ColumnName(int zero)
    {
        string name=""; for(int n=zero+1;n>0;n=(n-1)/26)name=(char)('A'+(n-1)%26)+name;
        return name;
    }
    private static void WriteCell(XmlWriter xml,int col,int row,object? value,int style)
    {
        xml.WriteStartElement("c",SheetNs);xml.WriteAttributeString("r",ColumnName(col)+row.ToString(CultureInfo.InvariantCulture));
        if(style!=0)xml.WriteAttributeString("s",style.ToString(CultureInfo.InvariantCulture));
        if(value is DateTime date)
        {
            xml.WriteElementString("v",SheetNs,date.ToOADate().ToString("R",CultureInfo.InvariantCulture));
        }
        else if(value is decimal amount)xml.WriteElementString("v",SheetNs,amount.ToString(CultureInfo.InvariantCulture));
        else if(value is int number)xml.WriteElementString("v",SheetNs,number.ToString(CultureInfo.InvariantCulture));
        else if(value is not null)
        {
            string str=Convert.ToString(value,CultureInfo.InvariantCulture)??"";
            if(str.Length>32767)throw new InvalidDataException("A text cell exceeds Excel's length limit. Export as CSV.");
            // Inline strings cannot be interpreted as formulas. Reject invalid XML
            // rather than silently dropping characters or truncating records.
            XmlConvert.VerifyXmlChars(str);
            xml.WriteAttributeString("t","inlineStr");xml.WriteStartElement("is",SheetNs);xml.WriteStartElement("t",SheetNs);
            xml.WriteAttributeString("xml","space","http://www.w3.org/XML/1998/namespace","preserve");xml.WriteString(str);xml.WriteEndElement();xml.WriteEndElement();
        }
        xml.WriteEndElement();
    }
}
