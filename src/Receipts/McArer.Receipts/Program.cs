using McArer.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults("receipts");

var app = builder.Build();
app.MapServiceDefaults();
app.Run();

public partial class Program;
