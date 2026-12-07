namespace SmartMeterReadingDash.Models.Dashboard
{
    public class BilledMeterReport
    {
        public string ConsRef { get; set; }
        public string MeterNo { get; set; }
        public string MeterMake { get; set; }
        public string Department {  get; set; }
        public string Division {  get; set; }
        public string Cycle {  get; set; }
        public string InvoiceNo { get; set; }
        public string BillDocNo { get; set; }
        public string BilledUnit {  get; set; }
        public string Name { get; set; }
        public string Address { get; set; }
        public string CurrentDemand { get; set; }
    }
}
