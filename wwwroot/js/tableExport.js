window.collabSpaceExport = {
    downloadCsv: function (filename, headers, rows) {
        const escapeCell = (val) => {
            const str = val === null || val === undefined ? "" : String(val);
            return `"${str.replace(/"/g, '""')}"`;
        };
        const lines = [
            headers.map(escapeCell).join(","),
            ...rows.map(r => r.map(escapeCell).join(","))
        ];
        const blob = new Blob(["\uFEFF" + lines.join("\r\n")], { type: "text/csv;charset=utf-8;" });
        this._triggerDownload(blob, filename.endsWith(".csv") ? filename : `${filename}.csv`);
    },

    downloadExcel: function (filename, sheetName, headers, rows) {
        const escXml = (val) => String(val ?? "")
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;");

        const buildRow = (cells, isHeader) =>
            "<Row>" + cells.map(c => {
                const isNum = !isHeader && typeof c === "number" && !isNaN(c);
                const type = isNum ? "Number" : "String";
                const style = isHeader ? ' ss:StyleID="Header"' : "";
                return `<Cell${style}><Data ss:Type="${type}">${escXml(c)}</Data></Cell>`;
            }).join("") + "</Row>";

        const xml = `<?xml version="1.0"?>
<?mso-application progid="Excel.Sheet"?>
<Workbook xmlns="urn:schemas-microsoft-com:office:spreadsheet"
 xmlns:ss="urn:schemas-microsoft-com:office:spreadsheet">
 <Styles>
  <Style ss:ID="Header"><Font ss:Bold="1"/></Style>
 </Styles>
 <Worksheet ss:Name="${escXml(sheetName || "Analytics")}">
  <Table>
   ${buildRow(headers, true)}
   ${rows.map(r => buildRow(r, false)).join("\n   ")}
  </Table>
 </Worksheet>
</Workbook>`;

        const blob = new Blob([xml], { type: "application/vnd.ms-excel;charset=utf-8;" });
        this._triggerDownload(blob, filename.endsWith(".xlsx") ? filename : `${filename}.xlsx`);
    },

    _triggerDownload: function (blob, filename) {
        const url = URL.createObjectURL(blob);
        const a = document.createElement("a");
        a.href = url;
        a.download = filename;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
    }
};