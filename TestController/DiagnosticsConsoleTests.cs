using LMCIS.controller.Utilities;
using Xunit;

namespace TestController
{
    public class DiagnosticsConsoleTests
    {
        [Fact]
        public void ShowingAllocatesOnceAndCanBeHiddenAndShownAgain()
        {
            var native = new FakeConsoleNativeAdapter();
            var console = new DiagnosticsConsole(native);

            Assert.True(console.TrySetVisible(true));
            Assert.True(console.IsVisible);
            Assert.True(console.TrySetVisible(true));
            Assert.Equal(1, native.AllocationCount);
            Assert.True(console.TrySetVisible(false));
            Assert.False(console.IsVisible);
            Assert.True(console.TrySetVisible(true));
            Assert.Equal(1, native.AllocationCount);
        }

        [Fact]
        public void NativeFailureIsReportedAndDoesNotMarkConsoleVisible()
        {
            var native = new FakeConsoleNativeAdapter { AllocationSucceeds = false };
            var console = new DiagnosticsConsole(native);

            Assert.False(console.TrySetVisible(true));
            Assert.False(console.IsVisible);
        }

        [Fact]
        public void VisibilityFailureIsReportedAndDoesNotChangeReportedState()
        {
            var native = new FakeConsoleNativeAdapter { VisibilitySucceeds = false };
            var console = new DiagnosticsConsole(native);

            Assert.False(console.TrySetVisible(true));
            Assert.False(console.IsVisible);
        }

        private sealed class FakeConsoleNativeAdapter : IConsoleNativeAdapter
        {
            public bool AllocationSucceeds = true;
            public bool VisibilitySucceeds = true;
            public int AllocationCount;
            public bool IsAttachedToConsole { get; private set; }
            public bool AllocateConsole()
            {
                AllocationCount++;
                IsAttachedToConsole = AllocationSucceeds;
                return AllocationSucceeds;
            }
            public bool SetVisible(bool visible) { return VisibilitySucceeds; }
        }
    }
}
