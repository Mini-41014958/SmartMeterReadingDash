
/* ============================================================
   RCM SMART METER READING DASHBOARD
   BILLED METER DETAILS
   File: wwwroot/js/dashboard/BilledMeter.js

   Features:
   1. Open billed details modal
   2. Load billed records from API
   3. Meter Make filter
   4. Department filter
   5. Division filter
   6. Cycle filter
   7. Clear filters
   8. Excel export
   9. CSV export
   10. Print
   ============================================================ */


/* ============================================================
   GLOBAL VARIABLES
   ============================================================ */

let allBilledDetails = [];
let filteredBilledDetails = [];
let billedDetailsLoading = false;


/* ============================================================
   EXPORT HEADERS
   ============================================================ */

const billedExportHeaders = [
    "S.No.",
    "Cons Ref",
    "Meter Number",
    "Meter Make",
    "Department",
    "Division",
    "Cycle",
    "Invoice No",
    "Bill Doc No",
    "Billed Unit",
    "Name",
    "Address",
    "Current Demand"
];


/* ============================================================
   DOCUMENT READY
   ============================================================ */

$(document).ready(function () {

    initializeBilledDetailsEvents();

});


/* ============================================================
   INITIALIZE EVENTS
   ============================================================ */

function initializeBilledDetailsEvents() {

    // Open modal from Billed count or percentage
    $("#billedMeters, #billedPercentage")
        .off("click.billedDetails")
        .on("click.billedDetails", function (e) {

            e.preventDefault();

            openBilledDetailsModal();

        });


    // Filter changes
    $("#billedMeterMakeFilter, #billedDepartmentFilter, #billedDivisionFilter, #billedCycleFilter")
        .off("change.billedDetails")
        .on("change.billedDetails", function () {

            applyBilledFilters();

        });


    // Clear filters
    $("#btnClearBilledFilters")
        .off("click.billedDetails")
        .on("click.billedDetails", function () {

            clearBilledFilters();

        });


    // Excel
    $("#btnExportBilledExcel")
        .off("click.billedDetails")
        .on("click.billedDetails", function () {

            exportBilledDetailsToExcel();

        });


    // CSV
    $("#btnExportBilledCSV")
        .off("click.billedDetails")
        .on("click.billedDetails", function () {

            exportBilledDetailsToCSV();

        });


    // Print
    $("#btnPrintBilledDetails")
        .off("click.billedDetails")
        .on("click.billedDetails", function () {

            printBilledDetails();

        });

}


/* ============================================================
   OPEN BILLED DETAILS MODAL
   ============================================================ */

function openBilledDetailsModal() {

    const modalElement = document.getElementById("billedDetailsModal");

    if (!modalElement) {

        console.error("Billed Details modal not found.");

        return;
    }

    const modal = bootstrap.Modal.getOrCreateInstance(modalElement);

    modal.show();

    loadBilledDetails();

}


/* ============================================================
   LOAD BILLED DETAILS FROM API
   ============================================================ */

async function loadBilledDetails() {

    if (billedDetailsLoading) {
        return;
    }

    const tbody = document.getElementById("billedDetailsBody");

    if (!tbody) {
        console.error("Billed details table body not found.");
        return;
    }

    const readingMonth = String(getReadingMonth() || "").trim();

    if (!readingMonth) {

        tbody.innerHTML = `
            <tr>
                <td colspan="13" class="text-center text-danger">
                    Please select a reading month.
                </td>
            </tr>`;

        return;
    }

    billedDetailsLoading = true;

    allBilledDetails = [];
    filteredBilledDetails = [];

    updateBilledFilterCounts();

    tbody.innerHTML = `
        <tr>
            <td colspan="13" class="text-center">
                <span class="spinner-border spinner-border-sm me-2"></span>
                Loading billed meter details...
            </td>
        </tr>`;

    try {

        const apiUrl =
            `${getApiUrl("dashboardapi/billed-meter")}` +
            `?readingMonth=${encodeURIComponent(readingMonth)}`;

        console.log("Billed Details API URL:", apiUrl);

        const response = await fetch(apiUrl, {
            method: "GET",
            headers: {
                "Accept": "application/json"
            },
            credentials: "same-origin"
        });

        if (!response.ok) {

            const errorText = await response.text();

            console.error(
                "Billed API Error:",
                response.status,
                errorText
            );

            throw new Error(
                `API Error ${response.status}: ${errorText}`
            );
        }

        const result = await response.json();

        console.log("Billed Details API Response:", result);

        allBilledDetails = normalizeBilledResponse(result);

        // Populate all four filters
        populateBilledFilters();

        // Initially display all records
        applyBilledFilters();

    }
    catch (error) {

        console.error("Billed Details Loading Error:", error);

        tbody.innerHTML = `
            <tr>
                <td colspan="13" class="text-center text-danger">
                    Unable to load billed meter details.
                    <br>
                    <small>${billedHtmlEncode(error.message)}</small>
                </td>
            </tr>`;

        allBilledDetails = [];
        filteredBilledDetails = [];

        updateBilledFilterCounts();

    }
    finally {

        billedDetailsLoading = false;

    }

}


/* ============================================================
   NORMALIZE API RESPONSE
   ============================================================ */

function normalizeBilledResponse(result) {

    if (Array.isArray(result)) {
        return result;
    }

    if (!result || typeof result !== "object") {
        return [];
    }

    const possibleArrays = [
        result.data,
        result.Data,
        result.records,
        result.Records,
        result.result,
        result.Result,
        result.items,
        result.Items
    ];

    for (const records of possibleArrays) {

        if (Array.isArray(records)) {
            return records;
        }

    }

    return [];

}


/* ============================================================
   GET FIELD VALUE
   ============================================================ */

function getBilledValue(item, ...keys) {

    if (!item) {
        return "";
    }

    for (const key of keys) {

        if (
            item[key] !== null &&
            item[key] !== undefined
        ) {
            return item[key];
        }

    }

    return "";

}


/* ============================================================
   HTML ENCODING
   ============================================================ */

function billedHtmlEncode(value) {

    return String(value ?? "").replace(/[&<>"']/g, function (char) {

        const entities = {
            "&": "&amp;",
            "<": "&lt;",
            ">": "&gt;",
            '"': "&quot;",
            "'": "&#39;"
        };

        return entities[char];

    });

}


/* ============================================================
   GET NORMALIZED EXPORT ROW
   ============================================================ */

function getBilledExportRow(item, index) {

    return [

        index + 1,

        getBilledValue(
            item,
            "consRef",
            "ConsRef",
            "caNo",
            "CANo"
        ),

        getBilledValue(
            item,
            "meterNo",
            "MeterNo",
            "meterNumber"
        ),

        getBilledValue(
            item,
            "meterMake",
            "MeterMake"
        ),

        getBilledValue(
            item,
            "department",
            "Department"
        ),

        getBilledValue(
            item,
            "division",
            "Division"
        ),

        getBilledValue(
            item,
            "cycle",
            "Cycle"
        ),

        getBilledValue(
            item,
            "invoiceNo",
            "InvoiceNo"
        ),

        getBilledValue(
            item,
            "billDocNo",
            "BillDocNo"
        ),

        getBilledValue(
            item,
            "billedUnit",
            "BilledUnit"
        ),

        getBilledValue(
            item,
            "name",
            "Name"
        ),

        getBilledValue(
            item,
            "address",
            "Address"
        ),

        getBilledValue(
            item,
            "currentDemand",
            "CurrentDemand"
        )

    ];

}


/* ============================================================
   POPULATE ALL FOUR FILTERS
   ============================================================ */

function populateBilledFilters() {

    populateBilledSelect(
        "billedMeterMakeFilter",
        allBilledDetails,
        ["meterMake", "MeterMake"],
        "All Meter Makes"
    );

    populateBilledSelect(
        "billedDepartmentFilter",
        allBilledDetails,
        ["department", "Department"],
        "All Departments"
    );

    populateBilledSelect(
        "billedDivisionFilter",
        allBilledDetails,
        ["division", "Division"],
        "All Divisions"
    );

    populateBilledSelect(
        "billedCycleFilter",
        allBilledDetails,
        ["cycle", "Cycle"],
        "All Cycles"
    );

}


/* ============================================================
   POPULATE INDIVIDUAL SELECT
   ============================================================ */

function populateBilledSelect(
    selectId,
    records,
    keys,
    defaultText
) {

    const select = document.getElementById(selectId);

    if (!select) {
        return;
    }

    const previousValue = select.value;

    const uniqueValues = new Map();

    records.forEach(function (item) {

        const value = String(
            getBilledValue(item, ...keys) ?? ""
        ).trim();

        if (value !== "") {

            const normalized = value.toLowerCase();

            if (!uniqueValues.has(normalized)) {
                uniqueValues.set(normalized, value);
            }

        }

    });

    const values = Array.from(uniqueValues.values())
        .sort((a, b) => a.localeCompare(b));

    let html = `
        <option value="">${billedHtmlEncode(defaultText)}</option>`;

    values.forEach(function (value) {

        html += `
            <option value="${billedHtmlEncode(value)}">
                ${billedHtmlEncode(value)}
            </option>`;

    });

    select.innerHTML = html;

    // Restore previous selection if it still exists
    const matchingValue = values.find(
        value => value === previousValue
    );

    select.value = matchingValue || "";

}


/* ============================================================
   APPLY ALL FOUR FILTERS
   ============================================================ */

function applyBilledFilters() {

    const meterMake = String(
        document.getElementById("billedMeterMakeFilter")?.value || ""
    ).trim().toLowerCase();

    const department = String(
        document.getElementById("billedDepartmentFilter")?.value || ""
    ).trim().toLowerCase();

    const division = String(
        document.getElementById("billedDivisionFilter")?.value || ""
    ).trim().toLowerCase();

    const cycle = String(
        document.getElementById("billedCycleFilter")?.value || ""
    ).trim().toLowerCase();


    filteredBilledDetails = allBilledDetails.filter(function (item) {

        const itemMeterMake = String(
            getBilledValue(item, "meterMake", "MeterMake")
        ).trim().toLowerCase();

        const itemDepartment = String(
            getBilledValue(item, "department", "Department")
        ).trim().toLowerCase();

        const itemDivision = String(
            getBilledValue(item, "division", "Division")
        ).trim().toLowerCase();

        const itemCycle = String(
            getBilledValue(item, "cycle", "Cycle")
        ).trim().toLowerCase();


        return (

            (!meterMake || itemMeterMake === meterMake) &&

            (!department || itemDepartment === department) &&

            (!division || itemDivision === division) &&

            (!cycle || itemCycle === cycle)

        );

    });


    renderBilledDetailsTable(filteredBilledDetails);

    updateBilledFilterCounts();

}


/* ============================================================
   UPDATE RECORD COUNTS
   ============================================================ */

function updateBilledFilterCounts() {

    const totalElement =
        document.getElementById("billedTotalCount");

    const filteredElement =
        document.getElementById("billedFilteredCount");


    if (totalElement) {

        totalElement.textContent =
            allBilledDetails.length.toLocaleString("en-IN");

    }

    if (filteredElement) {

        filteredElement.textContent =
            filteredBilledDetails.length.toLocaleString("en-IN");

    }

}


/* ============================================================
   CLEAR ALL FILTERS
   ============================================================ */

function clearBilledFilters() {

    const filterIds = [
        "billedMeterMakeFilter",
        "billedDepartmentFilter",
        "billedDivisionFilter",
        "billedCycleFilter"
    ];

    filterIds.forEach(function (id) {

        const element = document.getElementById(id);

        if (element) {
            element.value = "";
        }

    });

    applyBilledFilters();

}


/* ============================================================
   RENDER BILLED DETAILS TABLE
   ============================================================ */

function renderBilledDetailsTable(records) {

    const tbody = document.getElementById("billedDetailsBody");

    if (!tbody) {
        return;
    }

    if (!Array.isArray(records) || records.length === 0) {

        tbody.innerHTML = `
            <tr>
                <td colspan="13" class="text-center text-muted">
                    No billed meter records found.
                </td>
            </tr>`;

        return;
    }

    let html = "";

    records.forEach(function (item, index) {

        const row = getBilledExportRow(item, index);

        html += "<tr>";

        row.forEach(function (value, columnIndex) {

            let cellClass = "";

            // Numeric columns
            if (columnIndex === 9 || columnIndex === 12) {
                cellClass = ' class="text-end"';
            }

            // Address
            if (columnIndex === 11) {
                cellClass = ' class="billed-address"';
            }

            html += `
                <td${cellClass}>
                    ${billedHtmlEncode(value)}
                </td>`;

        });

        html += "</tr>";

    });

    tbody.innerHTML = html;

}


/* ============================================================
   CSV ESCAPE
   Prevent spreadsheet formula injection.
   ============================================================ */

function billedCsvEscape(value) {

    let text = String(value ?? "");

    if (/^[=+\-@\t\r]/.test(text)) {

        text = "'" + text;

    }

    return `"${text.replace(/"/g, '""')}"`;

}


/* ============================================================
   FILE NAME
   ============================================================ */

function getBilledFileName(extension) {

    const readingMonth = String(
        getReadingMonth() || "All_Months"
    ).replace(/[^a-zA-Z0-9_-]/g, "_");

    return `Billed_Meter_Details_${readingMonth}.${extension}`;

}


/* ============================================================
   EXPORT TO CSV
   Exports only filtered records.
   ============================================================ */

function exportBilledDetailsToCSV() {

    if (!filteredBilledDetails.length) {

        alert("No billed records available for export.");

        return;
    }

    const rows = [

        billedExportHeaders,

        ...filteredBilledDetails.map(function (item, index) {

            return getBilledExportRow(item, index);

        })

    ];

    const csvContent = rows.map(function (row) {

        return row.map(billedCsvEscape).join(",");

    }).join("\r\n");


    const blob = new Blob(
        ["\uFEFF" + csvContent],
        {
            type: "text/csv;charset=utf-8;"
        }
    );

    const url = URL.createObjectURL(blob);

    const link = document.createElement("a");

    link.href = url;
    link.download = getBilledFileName("csv");

    document.body.appendChild(link);

    link.click();

    document.body.removeChild(link);

    URL.revokeObjectURL(url);

}


/* ============================================================
   EXPORT TO EXCEL
   Requires XLSX library to be loaded.
   Exports only filtered records.
   ============================================================ */

function exportBilledDetailsToExcel() {

    if (!filteredBilledDetails.length) {

        alert("No billed records available for export.");

        return;
    }

    if (typeof XLSX === "undefined") {

        alert(
            "Excel library is not loaded. Please check XLSX script."
        );

        return;
    }

    const rows = [

        billedExportHeaders,

        ...filteredBilledDetails.map(function (item, index) {

            return getBilledExportRow(item, index);

        })

    ];


    const worksheet = XLSX.utils.aoa_to_sheet(rows);


    // Column widths
    worksheet["!cols"] = [

        { wch: 8 },
        { wch: 16 },
        { wch: 18 },
        { wch: 16 },
        { wch: 18 },
        { wch: 18 },
        { wch: 10 },
        { wch: 18 },
        { wch: 18 },
        { wch: 14 },
        { wch: 25 },
        { wch: 40 },
        { wch: 16 }

    ];


    // Header style (supported by style-enabled SheetJS builds)
    billedExportHeaders.forEach(function (header, index) {

        const cellAddress = XLSX.utils.encode_cell({
            r: 0,
            c: index
        });

        if (!worksheet[cellAddress]) {
            return;
        }

        worksheet[cellAddress].s = {

            font: {
                bold: true,
                color: {
                    rgb: "FFFFFF"
                }
            },

            fill: {
                patternType: "solid",
                fgColor: {
                    rgb: "0D6EFD"
                }
            },

            alignment: {
                horizontal: "center",
                vertical: "center"
            }

        };

    });


    worksheet["!autofilter"] = {
        ref: XLSX.utils.encode_range({
            s: { r: 0, c: 0 },
            e: {
                r: rows.length - 1,
                c: billedExportHeaders.length - 1
            }
        })
    };


    const workbook = XLSX.utils.book_new();

    XLSX.utils.book_append_sheet(
        workbook,
        worksheet,
        "Billed Details"
    );

    XLSX.writeFile(
        workbook,
        getBilledFileName("xlsx")
    );

}


/* ============================================================
   PRINT BILLED DETAILS
   Prints only filtered records.
   ============================================================ */

function printBilledDetails() {

    if (!filteredBilledDetails.length) {

        alert("No billed records available for printing.");

        return;
    }

    const readingMonth = String(
        getReadingMonth() || ""
    );

    const rows = filteredBilledDetails.map(function (item, index) {

        const values = getBilledExportRow(item, index);

        return `
            <tr>
                ${values.map(function (value, columnIndex) {

            let cssClass = "";

            if (columnIndex === 9 || columnIndex === 12) {
                cssClass = ' class="text-end"';
            }

            return `
                        <td${cssClass}>
                            ${billedHtmlEncode(value)}
                        </td>`;

        }).join("")}
            </tr>`;

    }).join("");


    const printWindow = window.open(
        "",
        "_blank",
        "width=1200,height=800"
    );

    if (!printWindow) {

        alert(
            "Please allow pop-ups to print billed meter details."
        );

        return;
    }


    printWindow.document.write(`

        <!DOCTYPE html>

        <html>

        <head>

            <title>Billed Meter Details</title>

            <meta charset="UTF-8">

            <style>

                * {
                    box-sizing: border-box;
                }

                body {
                    font-family: Arial, sans-serif;
                    padding: 15px;
                    color: #212529;
                }

                h2 {
                    text-align: center;
                    margin-bottom: 5px;
                    font-size: 20px;
                }

                .report-info {
                    text-align: center;
                    margin-bottom: 15px;
                    font-size: 12px;
                }

                table {
                    width: 100%;
                    border-collapse: collapse;
                    font-size: 9px;
                }

                th {
                    background: #0d6efd;
                    color: #ffffff;
                    font-weight: 700;
                    text-align: center;
                }

                th, td {
                    border: 1px solid #dee2e6;
                    padding: 5px;
                    vertical-align: middle;
                    overflow-wrap: anywhere;
                }

                tbody tr:nth-child(even) td {
                    background: #f8f9fa;
                }

                .text-end {
                    text-align: right;
                }

                @media print {

                    body {
                        padding: 0;
                    }

                    thead {
                        display: table-header-group;
                    }

                    tr {
                        page-break-inside: avoid;
                    }

                    @page {
                        size: landscape;
                        margin: 8mm;
                    }

                }

            </style>

        </head>

        <body>

            <h2>Billed Meter Details</h2>

            <div class="report-info">

                Reading Month:
                ${billedHtmlEncode(readingMonth)}

                &nbsp; | &nbsp;

                Total Records:
                ${filteredBilledDetails.length}

            </div>

            <table>

                <thead>
                    <tr>
                        ${billedExportHeaders.map(function (header) {

        return `
                                <th>
                                    ${billedHtmlEncode(header)}
                                </th>`;

    }).join("")}
                    </tr>
                </thead>

                <tbody>
                    ${rows}
                </tbody>

            </table>

        </body>

        </html>

    `);


    printWindow.document.close();

    printWindow.onload = function () {

        printWindow.focus();

        printWindow.print();

    };

}


/* ============================================================
   REFRESH BILLED DETAILS
   Call when reading month changes while modal is open.
   ============================================================ */

function refreshBilledDetails() {

    allBilledDetails = [];
    filteredBilledDetails = [];

    clearBilledFilters();

    if ($("#billedDetailsModal").hasClass("show")) {

        loadBilledDetails();

    }

}


/* ============================================================
   CLEAR BILLED DETAILS
   ============================================================ */

function clearBilledDetails() {

    allBilledDetails = [];
    filteredBilledDetails = [];

    const tbody = document.getElementById("billedDetailsBody");

    if (tbody) {

        tbody.innerHTML = `
            <tr>
                <td colspan="13" class="text-center text-muted">
                    No data loaded.
                </td>
            </tr>`;

    }

    clearBilledFilters();

    updateBilledFilterCounts();

}


/* ============================================================
   MODAL CLOSE EVENT
   ============================================================ */

$(document).on(
    "hidden.bs.modal",
    "#billedDetailsModal",
    function () {

        // Keep loaded records so reopening the modal can reuse them.
        // A new API request occurs when the user opens it again.

    }
);
