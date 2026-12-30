using CoolWSL.Core.Abstractions;
using CoolWSL.Core.Models;
using CoolWSL.Diagnostics.Status;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace CoolWSL.Tests.Diagnostics;

[TestClass]
public sealed class DashboardStatusServiceTests
{
    [TestMethod]
    public async Task GetSnapshotAsync_LoadsTheInventoryOnceAndSharesIt()
    {
        var inventoryTask = Task.FromResult(new WslDistroInventory(WslAvailability.Available, Array.Empty<WslDistro>(), "inventory"));
        var distroService = new Mock<IWslDistroService>();
        distroService.Setup(service => service.GetDistroInventoryAsync(It.IsAny<CancellationToken>())).Returns(inventoryTask);
        distroService.Setup(service => service.GetEnvironmentStatusAsync(inventoryTask, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WslEnvironmentStatus(WslAvailability.Available, "status", null, 2, null, "2.5.9", null));

        var snapshot = await new DashboardStatusService(distroService.Object).GetSnapshotAsync();

        Assert.AreSame(inventoryTask.Result, snapshot.DistroInventory);
        Assert.AreEqual("status", snapshot.EnvironmentStatus.Summary);
        distroService.Verify(service => service.GetDistroInventoryAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
