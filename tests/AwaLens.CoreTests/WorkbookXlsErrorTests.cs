using System;
using AwaLens.Core;
using Xunit;

namespace AwaLens.CoreTests;

public partial class WorkbookTests
{
    [Fact]
    public void Xls_EmptySheet_ThrowsFriendlyMessage()
    {
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(
            () => LensWorkbook.Parse(FixtureBytes("xls_empty.xls"), "xls_empty.xls"));
        Assert.Contains("为空", ex.Message);
    }

    [Fact]
    public void Xls_Encrypted_ThrowsFriendlyMessage()
    {
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(
            () => LensWorkbook.Parse(FixtureBytes("xls_encrypted.xls"), "xls_encrypted.xls"));
        Assert.Contains("加密", ex.Message);
        Assert.Contains("XLSX", ex.Message);
    }

    [Fact]
    public void Xls_Biff5_ThrowsUnsupportedFriendlyMessage()
    {
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(
            () => LensWorkbook.Parse(FixtureBytes("xls_biff5.xls"), "xls_biff5.xls"));
        Assert.Contains("BIFF8", ex.Message);
        Assert.Contains("另存为 XLSX", ex.Message);
    }

    [Fact]
    public void Xls_Corrupt_ThrowsWorkbookImportExceptionNotRaw()
    {
        WorkbookImportException ex = Assert.Throws<WorkbookImportException>(
            () => LensWorkbook.Parse(FixtureBytes("xls_corrupt.xls"), "xls_corrupt.xls"));
        Assert.Contains("XLS", ex.Message);
        Assert.Throws<WorkbookImportException>(
            () => LensWorkbook.ListSheets(FixtureBytes("xls_corrupt.xls"), "xls_corrupt.xls"));
    }
}
