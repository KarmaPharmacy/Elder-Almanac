using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Serialization;
using Xunit;

namespace AccountCataloger.Tests
{
    public class JsonCodecAndResourceTests
    {
        [Fact]
        public void JsonCodec_RoundTripsLargeDictionaryCleanly()
        {
            var payload = new Dictionary<string, string>();
            for (int i = 0; i < 35000; i++)
            {
                payload["Item_" + i] = "https://images.uesp.net/thumb/item_" + i + "/400px-item.jpg";
            }

            string json = JsonCodec.Serialize(payload, indented: false);
            Assert.True(Encoding.UTF8.GetByteCount(json) > 2 * 1024 * 1024);

            var decoded = JsonCodec.Deserialize<Dictionary<string, string>>(json);
            Assert.NotNull(decoded);
            Assert.Equal(35000, decoded.Count);
            Assert.Equal(payload["Item_42"], decoded["Item_42"]);
        }

        [Fact]
        public void JsonCodec_ParseObject_HandlesEmptyAndWhitespace()
        {
            var empty = JsonCodec.ParseObject("  ");
            Assert.Empty(empty);
        }

        [Fact]
        public void EmbeddedMountTiersResource_LoadsExpectedKeys()
        {
            var asm = typeof(JsonCodec).Assembly;
            string? resName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith("uesp_mount_tiers.json", System.StringComparison.OrdinalIgnoreCase));

            Assert.False(string.IsNullOrEmpty(resName));

            string json;
            using (var stream = asm.GetManifestResourceStream(resName!)!)
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                json = reader.ReadToEnd();
            }

            var root = JsonCodec.ParseObject(json);
            Assert.True(root.ContainsKey("radiant"));
            Assert.True(root.ContainsKey("apex"));
            Assert.True(root.ContainsKey("legendary"));
        }

        [Fact]
        public void LuaValue_TypesAndAccessorsWork()
        {
            Assert.True(LuaValue.Nil.IsNil);
            Assert.True(LuaValue.FromBool(true).AsBool());
            Assert.Equal(42L, LuaValue.FromNumber(42).AsLong());
            Assert.Equal(3.5, LuaValue.FromNumber(3.5).AsDouble());
            Assert.Equal("hello", LuaValue.FromString("hello").AsString());
        }
    }
}
