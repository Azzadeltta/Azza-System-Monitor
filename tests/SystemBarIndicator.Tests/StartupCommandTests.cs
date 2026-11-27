using System;
using SystemBarIndicator.Configuration;
using Xunit;

namespace SystemBarIndicator.Tests
{
    public class StartupCommandTests
    {
        private const string Exe = @"C:\Users\me\AppData\Local\Programs\SystemBarIndicator\SystemBarIndicator.exe";
        private const string Launcher = @"C:\Users\me\AppData\Local\Programs\SystemBarIndicator\launch.vbs";
        private const string Sys = @"C:\WINDOWS\system32";

        [Fact]
        public void Build_WithoutLauncher_StartsTheExeDirectly()
        {
            Assert.Equal("\"" + Exe + "\"", StartupCommand.Build(Exe, null, Sys));
            Assert.Equal("\"" + Exe + "\"", StartupCommand.Build(Exe, "", Sys));
            Assert.Equal("\"" + Exe + "\"", StartupCommand.Build(Exe, "   ", Sys));
        }

        [Fact]
        public void Build_WithLauncher_NamesTheExeAndAsksItToHandOver()
        {
            Assert.Equal("\"" + Exe + "\" --autostart", StartupCommand.Build(Exe, Launcher, Sys));
        }

        [Fact]
        public void LauncherCommand_IsWscriptWithTheQuotedLauncher()
        {
            var (file, arguments) = StartupCommand.LauncherCommand(Launcher, Sys + "\\");
            Assert.Equal(Sys + "\\wscript.exe", file);
            Assert.Equal("\"" + Launcher + "\"", arguments);
        }

        [Fact]
        public void Build_ToleratesTrailingBackslashOnSystemDirectory()
        {
            Assert.Equal(
                StartupCommand.Build(Exe, Launcher, Sys),
                StartupCommand.Build(Exe, Launcher, Sys + "\\"));
        }

        [Fact]
        public void Build_QuotesPathsWithSpacesOnce()
        {
            const string spaced = @"C:\Program Files\My Tools\SystemBarIndicator.exe";
            Assert.Equal("\"" + spaced + "\"", StartupCommand.Build(spaced, null, Sys));
            // An already-quoted path is not quoted twice.
            Assert.Equal("\"" + spaced + "\"", StartupCommand.Build("\"" + spaced + "\"", null, Sys));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void Build_RequiresAnExePath(string? exe)
        {
            Assert.Throws<ArgumentException>(() => StartupCommand.Build(exe!, null, Sys));
        }

        [Fact]
        public void IsApproved_MissingOrEmptyValue_CountsAsEnabled()
        {
            Assert.True(StartupCommand.IsApproved(null));
            Assert.True(StartupCommand.IsApproved(Array.Empty<byte>()));
        }

        [Theory]
        [InlineData((byte)0x02, true)]
        [InlineData((byte)0x06, true)]
        [InlineData((byte)0x03, false)]
        [InlineData((byte)0x07, false)]
        public void IsApproved_ReadsTaskManagersMarker(byte first, bool expected)
        {
            // Task Manager writes 12 bytes: the state byte, padding, then a FILETIME.
            var value = new byte[12];
            value[0] = first;
            Assert.Equal(expected, StartupCommand.IsApproved(value));
        }
    }
}
