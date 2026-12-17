using Market.Application.Common;
using Market.Application.Modules.Buyback.Appointments.Queries.List;
using Market.Application.Modules.Buyback.Appointments.Queries.ListFreeSlots;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.List;
using System.Net;
using System.Net.Http.Json;

namespace Market.Tests.BuybackTests.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public class AppointmentIntegrationTests
{
    private readonly CustomWebApplicationFactory<Program> _factory;

    public AppointmentIntegrationTests(CustomWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Customer_ChangesTimeOfSeededAppointment_EmployeeSeesIt()
    {
        // Arrange: BUY-0002 from the seeder has an appointment
        var customer = await _factory.GetAuthenticatedClientAsync("iris.memic@email.com", "Customer123!");
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);
        var requests = await customer.GetFromJsonAsync<PageResult<ListBuybackRequestsQueryDto>>("/BuybackRequests?search=buy-0002");
        var id = Assert.Single(requests!.Items).Id;

        // Act: take the last free time, about 30 days ahead
        var before = await customer.GetFromJsonAsync<List<ListFreeSlotsQueryDto>>("/Appointments/free-slots");
        var newTime = before![^1].StartsAtUtc;
        var day = newTime.ToString("yyyy-MM-dd");
        var schedule = await customer.PutAsJsonAsync($"/BuybackRequests/{id}/appointment", new { StartsAtUtc = newTime });
        var after = await customer.GetFromJsonAsync<List<ListFreeSlotsQueryDto>>("/Appointments/free-slots");
        var list = await employee.GetFromJsonAsync<List<ListAppointmentsQueryDto>>($"/Appointments?date={day}");
        var listByCustomer = await customer.GetAsync($"/Appointments?date={day}");
        var rejectByCustomer = await customer.PutAsJsonAsync($"/BuybackRequests/{id}/reject-after-appointment", new { Reason = "x" });
        var rejectTooEarly = await employee.PutAsJsonAsync($"/BuybackRequests/{id}/reject-after-appointment", new { Reason = "Kupac nije došao" });

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, schedule.StatusCode);
        Assert.DoesNotContain(after!, x => x.StartsAtUtc == newTime);
        var appointment = Assert.Single(list!);
        Assert.Equal(id, appointment.BuybackRequestId);
        Assert.Equal(newTime, appointment.StartsAtUtc);
        Assert.Equal(HttpStatusCode.Forbidden, listByCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, rejectByCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rejectTooEarly.StatusCode);
    }

    [Fact]
    public async Task List_WithoutDateOrLogin_ReturnsError()
    {
        // Arrange
        var employee = await _factory.GetAuthenticatedClientAsync(
            CustomWebApplicationFactory<Program>.EmployeeEmail, CustomWebApplicationFactory<Program>.EmployeePassword);

        // Act
        var withoutDate = await employee.GetAsync("/Appointments");
        var withoutLogin = await _factory.CreateClient().GetAsync("/Appointments/free-slots");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, withoutDate.StatusCode);
        Assert.Contains("Datum je obavezan.", await withoutDate.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, withoutLogin.StatusCode);
    }
}
