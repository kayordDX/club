using Club.Jobs;
using JobMaster.Abstractions.Models.Attributes;
using JobMaster.Abstractions.StaticRecurringSchedules;
using Shouldly;

namespace IntegrationTests.Jobs;

public class BackgroundJobRegistrationTests
{
    [Fact]
    public void BookingExpiry_HasStableDefinitionAndRecurringSchedule()
    {
        Attribute.IsDefined(typeof(ClearExpiredBookingsHandler), typeof(JobMasterDefinitionIdAttribute)).ShouldBeTrue();
        Attribute.IsDefined(typeof(ClearExpiredBookingsHandler), typeof(TimeSpanIntervalScheduleAttribute)).ShouldBeTrue();
    }
}
