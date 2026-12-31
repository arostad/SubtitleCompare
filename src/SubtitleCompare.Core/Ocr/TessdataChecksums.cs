using System.Security.Cryptography;

namespace SubtitleCompare.Core.Ocr;

/// <summary>
/// Pinned SHA-256 checksums for Tesseract LSTM <c>.traineddata</c> files from
/// <c>tesseract-ocr/tessdata</c> at commit <see cref="PinnedCommit"/>.
/// Downloads fail closed if a language is unpinned or its hash does not match.
/// </summary>
public static class TessdataChecksums
{
    public const string PinnedCommit = "59bfb6f4a13eb11896bbc2eeae0f98f2a2f63cc8";

    public const string DownloadBase =
        "https://github.com/tesseract-ocr/tessdata/raw/" + PinnedCommit + "/";

    public static readonly IReadOnlyDictionary<string, string> Sha256ByLanguage =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
        ["ara"] = "2005976778bbc14fc56a4ea8d43c6080847aeee72fcc2201488f240daca15c5b",
        ["ben"] = "6023b62209ffcc089452781ab963144f7b21cea78f61d1cfb0d98d490249f828",
        ["bos"] = "cd8ef800d50d93bd389e2f0b01a5625a9aa3a524ffeea444e81416602ca9feeb",
        ["bul"] = "92f77d515fb6ae472b239ad09d0c04d06539c24048243f08cde8d174b8176f0d",
        ["cat"] = "1b1fef9e70d8ce9ba0ec92d507142c8dc57f40fd6fb0039c13de23a94232baa7",
        ["ces"] = "ce861ed1dc20e74db449c4636d44a83042cd2aeb8cd95c9008293b5d0f79023a",
        ["chi_sim"] = "fc05d89ab31d8b4e226910f16a8bcbf78e43bae3e2580bb5feefd052efdab363",
        ["chi_tra"] = "559067dc0f7c94788884742129d66a0117dde7f4ff12b263d92147173497db14",
        ["cym"] = "4d4096e891105a85388e6d49a39b5135342fb612dfd135fec2bd0fe22e4bf38e",
        ["dan"] = "222fb5ad1ab131f7e8901943d6e3a8e733af30db36c2ef21e4dafbdda1aa39ca",
        ["deu"] = "896b3b4956503ab9daa10285db330881b2d74b70d889b79262cc534b9ec699a4",
        ["ell"] = "0f6b8b440984fe9158019d722c624f32a62e0f99b21f2247492190a450a81ec2",
        ["eng"] = "daa0c97d651c19fba3b25e81317cd697e9908c8208090c94c3905381c23fc047",
        ["est"] = "f4a18201770596d0dbbfbb163854c0c01433916955d695e372c72fe3a17abecb",
        ["fas"] = "0b3b15e9ccbe435825187fa7a2bb227f555dd37cf85126c6cf459ca4a69b929f",
        ["fin"] = "4facea6a34f094af267a002eb12695472c79363b72bac204132b9f6a6df283f1",
        ["fra"] = "eac01c1d72540d6090facb7b2f42dd0a2ee8fc57c5be1b20548ae668e2761913",
        ["gle"] = "b3765d4398189e592cc21507e969f3b4c1840d85a31133de25456df67f8107e1",
        ["heb"] = "7da6ea6b7a2620ec8e8b41de2967a13d429635a56657a0b30b622501a573d3e1",
        ["hin"] = "cc76d09fa4fed1c7a4674046e25e63760d0c9bfdce390a52113462c34a556ee6",
        ["hrv"] = "f7555706fe411515018883187a80bf78dcd6aee4cc4fbce84f8c6730ab594735",
        ["hun"] = "b127f98a078bb824f6252d523207d905eaf74f0002c274ebc79f9c9b6c255a70",
        ["ind"] = "45adaade8715f553c108334f603f24e4bc902fc6763892b5a9245afe230c82b4",
        ["isl"] = "f82200939af94ab676c1d5e15c6d35c1f96946eebce0f8414a0aa72c26e252c2",
        ["ita"] = "4f7476c611312beb8f8e182888da08ea642d9824ae4402cc6235f61ab1406406",
        ["jpn"] = "6f416b902d129d8cc28e99c33244034b1cf52549e8560f6320b06d317852159a",
        ["kor"] = "9520bfe9e3cfc38d4a808e036b0287c88a1d37fb80b9a0a23928ddccdd20595b",
        ["lav"] = "82811da3f1dfed36edbd5b33e276ae7b25e5e66bd949df5babea797688af1a3b",
        ["lit"] = "7b9ab52417fb089dbce87fd414fadd9d68082df52752851b9cc5adc1f85c4f72",
        ["msa"] = "5611743c04d9d31be2755e50aac86d815caf89866bf7e1ca2774286515d2ff54",
        ["nld"] = "b1f6767f50daf5903802fb970e7b9f64ee1f12be0b2b324dfdf8e8b05771572f",
        ["nor"] = "b859e4de24d2d23900d993d74819d33339255414057b5098dad2819a1894aa22",
        ["pol"] = "179e91afb3232949288a4e186de44eb0beffb6a295283bebf4af35a36b380b3c",
        ["por"] = "016c6a371bb1e4c48fe521908cf3ba3d751fade0ab846ad5d4086b563f5c528c",
        ["ron"] = "153c82c80718529883a9e79110908024bef62855d9d5a0b7f2590fcb80dee629",
        ["rus"] = "681be2c2bead1bc7bd235df88c44e8e60ae73ae866840c0ad4e3b4c247bd37c2",
        ["slk"] = "3345397e1649aa7b67888a1928f04d18879e0746bd00a3aaff0d3a17cbbd2731",
        ["slv"] = "4ef3d3ff425aaf2985ab9325623a59df8cbd2ad42a3fc83e790ddc522a958418",
        ["spa"] = "0b0fcbb4665189e01ab8019e591f014dd7260460de072543edd4b2cb4ede7c96",
        ["srp"] = "14f08db51ae3ea5bb2732bb48c09955900d8aac146aeff86d27d1b38822da2c9",
        ["swe"] = "24e2dd15cc0088d211c5f1bd49971e600317f201502deadbc417f0ffd6c9a6f8",
        ["tam"] = "aebae0473d38b9d0f9ce75183b4334830bcabaef80dd0dc0bb502870ed6a1066",
        ["tel"] = "7d092812889dc8bb1f42d93b8d98f6985278009e31ced30ff434ee0e3b44983d",
        ["tgl"] = "767262b949901ea733023999f1b2d451f0fe82004166bd6b1074f8361967da8b",
        ["tha"] = "88032a9f21accff825efaed29604eb8a534e265cf8058a95ea5417a6df91c005",
        ["tur"] = "489b9504e80d7184ed1ac9a1976647884ee71149da231ff3c2c1dc15370f2f3d",
        ["ukr"] = "640c9fbda1ac45d1c88741ef01c688c337559c37f563c36e62e7e5f990a60893",
        ["urd"] = "80bc282fbbae99abd6b407084c401a930ddc49343719109e650d779531fc7a97",
        ["vie"] = "164d9bed7e5a6444586d39434cc1adf4df976cfe23cffd6468e444c94703640a",
        };

    public static bool TryGetExpectedSha256(string language, out string sha256)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            sha256 = "";
            return false;
        }

        return Sha256ByLanguage.TryGetValue(language.Trim(), out sha256!);
    }

    public static bool VerifyFile(string filePath, string language)
    {
        if (!TryGetExpectedSha256(language, out var expected) || !File.Exists(filePath))
            return false;

        try
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var actual = Convert.ToHexStringLower(SHA256.HashData(stream));
            return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
