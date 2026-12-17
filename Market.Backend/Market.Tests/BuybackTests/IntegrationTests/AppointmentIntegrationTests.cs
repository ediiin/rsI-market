using Market.Application.Common;
using Market.Application.Modules.Buyback.Appointments.Queries.List;
using Market.Application.Modules.Buyback.Appointments.Queries.ListFreeSlots;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.GetById;
using Market.Application.Modules.Buyback.BuybackRequests.Queries.List;
using Market.Domain.Entities.Buyback;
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
    public async Task Customer_ChangesTimeOfSeededAppointment_EmployeeSeesAndCompletesIt()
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

        // Act: the customer comes earlier and sells the item
        var body = new { ConditionGrade = 3, FinalPrice = 55.50m, PayoutMethod = 1, Note = "Baterija je dobra" };
        var completeByCustomer = await customer.PutAsJsonAsync($"/BuybackRequests/{id}/complete", body);
        var completeWithoutData = await employee.PutAsJsonAsync($"/BuybackRequests/{id}/complete", new { });
        var complete = await employee.PutAsJsonAsync($"/BuybackRequests/{id}/complete", body);
        var completeAgain = await employee.PutAsJsonAsync($"/BuybackRequests/{id}/complete", body);
        var completed = await customer.GetFromJsonAsync<GetBuybackRequestByIdQueryDto>($"/BuybackRequests/{id}");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, schedule.StatusCode);
        Assert.DoesNotContain(after!, x => x.StartsAtUtc == newTime);
        var appointment = Assert.Single(list!);
        Assert.Equal(id, appointment.BuybackRequestId);
        Assert.Equal(newTime, appointment.StartsAtUtc);
        Assert.Equal(HttpStatusCode.Forbidden, listByCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, rejectByCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, rejectTooEarly.StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, completeByCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, completeWithoutData.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, complete.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, completeAgain.StatusCode);
        Assert.Equal(BuybackStatus.Completed, completed!.Status);
        Assert.Equal(AppointmentStatus.Completed, completed.Appointment!.Status);
        Assert.Equal(55.50m, completed.Appraisal!.FinalPrice);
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
