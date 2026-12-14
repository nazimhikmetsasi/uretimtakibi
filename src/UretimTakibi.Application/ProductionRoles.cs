namespace UretimTakibi.Application;

public static class ProductionRoles
{
    public const string Operator = "Operator";
    public const string Quality = "Quality";
    public const string Supervisor = "Supervisor";
    public const string ProductionEditors = Operator + "," + Supervisor;
    public const string TraceReaders = Quality + "," + Supervisor;
    public const string Purchasing = "Purchasing";
    public const string MaterialPlanners = Supervisor + "," + Purchasing;
    public const string Sales = "Sales";
    public const string SalesUsers = Sales + "," + Supervisor;
}
