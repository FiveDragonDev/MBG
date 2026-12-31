using MBG.Graphics.Backend.OpenGL;
using MBG.Graphics.Backend.OpenGL.Devices;
using Xunit;

namespace MBG.Graphics.OpenGL.Tests
{
    public class OptionsTests
    {
        [Fact]
        public void ActualContextMustMeetRequestWithoutVersionFallback()
        {
            OpenGLOptions request = new() { RequestedVersion = new(4, 3) };
            OpenGLDeviceInformation actual = new(new(4, 6), "4.6", "4.60", "test", "test", 4096, 16, 16)
            {
                Profile = OpenGLProfile.Core, ForwardCompatible = true, DepthBits = 24, StencilBits = 8
            };

            GLGraphicsDevice.ValidateConfiguration(request, actual);
            
            Assert.Throws<NotSupportedException>(() => GLGraphicsDevice.ValidateConfiguration(request, actual with { ContextVersion = new(3, 3) }));
            Assert.Throws<NotSupportedException>(() => GLGraphicsDevice.ValidateConfiguration(request, actual with { Profile = OpenGLProfile.Compatibility }));
            Assert.Throws<NotSupportedException>(() => GLGraphicsDevice.ValidateConfiguration(request, actual with { DepthBits = 16 }));
            Assert.Throws<NotSupportedException>(() => GLGraphicsDevice.ValidateConfiguration(request with { DebugContext = true }, actual));
            Assert.Throws<NotSupportedException>(() => GLGraphicsDevice.ValidateConfiguration(request with { SrgbCapable = true }, actual));
            Assert.Throws<NotSupportedException>(() => GLGraphicsDevice.ValidateConfiguration(request with { Samples = 4 }, actual));
            
            GLGraphicsDevice.ValidateConfiguration(request with { Samples = 4 }, actual with { Samples = 8 });
        }

        [Fact]
        public void DefaultsAndIndependentRequestsRequireNoNativeInitialization()
        {
            OpenGLBackend defaults = new();
            OpenGLBackend custom = new(new() { RequestedVersion = new(4, 6), DebugContext = true, Samples = 4 });

            Assert.Equal(new Version(3, 3), defaults.Options.RequestedVersion);
            Assert.False(defaults.Options.DebugContext);
            
            Assert.Equal(4, custom.Options.Samples);
            Assert.Equal(new Version(4, 6), custom.Options.RequestedVersion);
        }

        [Theory]
        [InlineData(2, 1)]
        [InlineData(3, 2)]
        public void RejectsUnsupportedBaseline(int major, int minor) =>
            Assert.Throws<ArgumentException>(() => new OpenGLBackend(new() { RequestedVersion = new(major, minor) }));

        [Fact]
        public void RejectsAmbiguousVersionAndInvalidOptions()
        {
            Assert.Throws<ArgumentException>(() => new OpenGLBackend(new() { RequestedVersion = new(3, 3, 0) }));
            Assert.Throws<ArgumentNullException>(() => new OpenGLBackend(new() { RequestedVersion = null! }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenGLBackend(new() { Profile = (OpenGLProfile)99 }));
            Assert.Throws<ArgumentException>(() => new OpenGLBackend(new() { Profile = OpenGLProfile.Compatibility }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenGLBackend(new() { DepthBits = -1 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenGLBackend(new() { StencilBits = -1 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenGLBackend(new() { Samples = -1 }));
            Assert.Throws<ArgumentException>(() => new OpenGLBackend(new() { Samples = 1 }));
            _ = new OpenGLBackend(new() { Profile = OpenGLProfile.Compatibility, ForwardCompatible = false });
        }
    }
}
