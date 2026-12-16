using System.IO;
using System.Text;
using AccountCataloger.Core.Models;
using AccountCataloger.Core.Parsing;
using Xunit;

namespace AccountCataloger.Tests
{
    public class LuaTableParserTests
    {
        [Fact]
        public void ParseFile_HandlesCommentsStringsEscapesUtf8NumbersBooleansAndArrays()
        {
            const string lua = @"
-- Sample SavedVariables header
TestVars = {
    [""escQuote""] = ""He said \""Hi\\Bye\"""",
    [""utf8Seq""] = ""Caf\195\169"",
    [""sci""] = 1.5e3,
    [""neg""] = -42,
    [""flagTrue""] = true,
    [""flagFalse""] = false,
    [""nothing""] = nil,
    [""seqList""] = {
        [1] = ""First"",
        [2] = ""Second"",
    },
    [""sparseMap""] = {
        [70] = ""House 70"",
        [71] = ""House 71"",
    },
    bareKey = { ""a"", ""b"", 3 },
}
";
            var root = LuaTableParser.ParseFile(lua);
            Assert.True(root.ContainsKey("TestVars"));
            var tv = root["TestVars"];
            Assert.Equal("He said \"Hi\\Bye\"", tv.GetString("escQuote"));
            Assert.Equal("Café", tv.GetString("utf8Seq"));
            Assert.Equal(1500.0, tv.GetDouble("sci"));
            Assert.Equal(-42L, tv.GetLong("neg"));
            Assert.True(tv.GetBool("flagTrue"));
            Assert.False(tv.GetBool("flagFalse"));
            Assert.True(tv.Get("nothing").IsNil);

            var seq = tv.Get("seqList");
            Assert.True(seq.IsList);
            Assert.Equal(2, seq.AsList().Count);
            Assert.Equal("First", seq.AsList()[0].AsString());

            var sparse = tv.Get("sparseMap");
            Assert.True(sparse.IsMap);
            Assert.Equal("House 70", sparse.GetString("70"));

            var bare = tv.Get("bareKey");
            Assert.True(bare.IsList);
            Assert.Equal("b", bare.AsList()[1].AsString());
            Assert.Equal(3L, bare.AsList()[2].AsLong());
        }

        [Fact]
        public void ParseTableAssignment_ParsesTtcPriceTableFastPathCleanly()
        {
            const string ttcLua = @"
function TTC:Init()
  self.PriceTable={TimeStamp=1795000000,Data={[101]={[4]={[210]={[-1]={A=1500.5,S=1200,SA=1450,N=900,X=2200,EC=8,SE=3},},},},}}
end
";
            LuaValue tbl = LuaTableParser.ParseTableAssignment(ttcLua, "self.PriceTable=");
            Assert.Equal(1795000000L, tbl.GetLong("TimeStamp"));
            var leaf = tbl.Get("Data").Get("101").Get("4").Get("210").Get("-1");
            Assert.Equal(1500.5, leaf.GetDouble("A"));
            Assert.Equal(3L, leaf.GetLong("SE"));
        }

        [Fact]
        public void UnwrapAccountCatalogerVars_SupportsMultiServerAndTopLevelAccounts()
        {
            const string multi = @"
AccountCatalogerVars = {
    [""NA Megaserver""] = {
        [""@Alpha""] = {
            [""$AccountWide""] = { [""lastUpdated""] = 100 },
        },
        [""@Beta""] = {
            [""CustomProfile""] = { [""characters""] = {} },
        },
    },
    [""EU Megaserver""] = {
        [""@Beta""] = {
            [""$AccountWide""] = { [""lastUpdated""] = 200 },
        },
    },
    [""@LegacyAcc""] = {
        [""$AccountWide""] = { [""lastUpdated""] = 300 },
    },
}
";
            var entries = SavedVarsLoader.UnwrapAccountCatalogerVars(LuaTableParser.ParseFile(multi));
            Assert.Equal(4, entries.Count);
            Assert.Contains(entries, e => e.Server == "NA Megaserver" && e.Account == "@Alpha");
            Assert.Contains(entries, e => e.Server == "NA Megaserver" && e.Account == "@Beta");
            Assert.Contains(entries, e => e.Server == "EU Megaserver" && e.Account == "@Beta");
            Assert.Contains(entries, e => e.Server == "Default" && e.Account == "@LegacyAcc");
        }

        [Fact]
        public void ReadFileShared_ReadsWhileAnotherWriterHoldsSharedWriteHandle()
        {
            string tempFile = Path.Combine(Path.GetTempPath(), "ac_shared_" + System.Guid.NewGuid().ToString("N") + ".lua");
            try
            {
                using (var writer = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
                {
                    byte[] bytes = Encoding.UTF8.GetBytes("AccountCatalogerVars = { [\"@Test\"] = {} }");
                    writer.Write(bytes, 0, bytes.Length);
                    writer.Flush();

                    string readBack = SavedVarsLoader.ReadFileShared(tempFile);
                    Assert.Contains("@Test", readBack);
                }
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }
    }
}
