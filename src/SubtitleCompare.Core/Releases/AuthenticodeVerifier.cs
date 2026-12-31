using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace SubtitleCompare.Core.Releases;

/// <summary>
/// Verifies a Windows binary's Authenticode signature using WinVerifyTrust (valid chain)
/// and checks that the embedded signer certificate has CN=Andrew Rostad. Fails closed.
/// </summary>
public static class AuthenticodeVerifier
{
    public const string ExpectedSignerCommonName = "Andrew Rostad";

    private static readonly Guid WinTrustActionGenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
    private const uint WtdUiNone = 2;
    private const uint WtdRevokeWholeChain = 1;
    private const uint WtdChoiceFile = 1;
    private const uint WtdStateActionVerify = 1;
    private const uint WtdStateActionClose = 2;
    private const uint WtdCacheOnlyUrlRetrieval = 0x00000004;

    private const int CertQueryObjectFile = 1;
    private const int CertQueryContentFlagPkcs7SignedEmbed = 1 << 10;
    private const int CertQueryFormatFlagBinary = 1 << 1;
    private const int CmsgSignerCertInfoParam = 7;
    private const uint X509AsnEncoding = 0x00000001;
    private const uint Pkcs7AsnEncoding = 0x00010000;
    private const uint CertFindSubjectCert = 11 << 16;

    /// <summary>Throws <see cref="InvalidOperationException"/> unless the file has a valid Authenticode signature by CN=Andrew Rostad.</summary>
    public static void Verify(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            throw new InvalidOperationException("The downloaded update file could not be found for signature verification.");

        if (!OperatingSystem.IsWindows())
            throw new InvalidOperationException("Authenticode signature verification is only supported on Windows.");

        var fullPath = Path.GetFullPath(filePath);
        if (!VerifyTrustChain(fullPath))
            throw new InvalidOperationException("The downloaded update failed its Authenticode signature check.");

        var subject = ReadEmbeddedSignerSubject(fullPath);
        if (!IsExpectedSignerSubject(subject))
            throw new InvalidOperationException("The downloaded update was not signed by the expected publisher.");
    }

    public static bool IsExpectedSignerSubject(string? subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
            return false;

        foreach (var part in subject.Split(','))
        {
            var trimmed = part.Trim();
            if (trimmed.StartsWith("CN=", StringComparison.OrdinalIgnoreCase))
            {
                var cn = trimmed[3..].Trim().Trim('"');
                if (string.Equals(cn, ExpectedSignerCommonName, StringComparison.Ordinal))
                    return true;
            }
        }

        return false;
    }

    private static bool VerifyTrustChain(string filePath)
    {
        var fileInfo = new WinTrustFileInfo
        {
            cbStruct = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
            pcwszFilePath = Marshal.StringToCoTaskMemUni(filePath),
            hFile = IntPtr.Zero,
            pgKnownSubject = IntPtr.Zero,
        };

        var pFileInfo = Marshal.AllocCoTaskMem(Marshal.SizeOf<WinTrustFileInfo>());
        try
        {
            Marshal.StructureToPtr(fileInfo, pFileInfo, false);
            var data = new WinTrustData
            {
                cbStruct = (uint)Marshal.SizeOf<WinTrustData>(),
                dwUIChoice = WtdUiNone,
                fdwRevocationChecks = WtdRevokeWholeChain,
                dwUnionChoice = WtdChoiceFile,
                pFile = pFileInfo,
                dwStateAction = WtdStateActionVerify,
                dwProvFlags = WtdCacheOnlyUrlRetrieval,
            };

            var action = WinTrustActionGenericVerifyV2;
            var status = WinVerifyTrust(IntPtr.Zero, ref action, ref data);
            data.dwStateAction = WtdStateActionClose;
            _ = WinVerifyTrust(IntPtr.Zero, ref action, ref data);
            return status == 0;
        }
        finally
        {
            Marshal.FreeCoTaskMem(pFileInfo);
            if (fileInfo.pcwszFilePath != IntPtr.Zero)
                Marshal.FreeCoTaskMem(fileInfo.pcwszFilePath);
        }
    }

    private static string? ReadEmbeddedSignerSubject(string filePath)
    {
        IntPtr hStore = IntPtr.Zero;
        IntPtr hMsg = IntPtr.Zero;
        IntPtr pCertInfo = IntPtr.Zero;
        IntPtr pCertContext = IntPtr.Zero;
        try
        {
            if (!CryptQueryObject(
                CertQueryObjectFile,
                filePath,
                CertQueryContentFlagPkcs7SignedEmbed,
                CertQueryFormatFlagBinary,
                0,
                out _,
                out _,
                out _,
                out hStore,
                out hMsg,
                IntPtr.Zero))
            {
                return null;
            }

            uint cbData = 0;
            if (!CryptMsgGetParam(hMsg, CmsgSignerCertInfoParam, 0, IntPtr.Zero, ref cbData) || cbData == 0)
                return null;

            pCertInfo = Marshal.AllocHGlobal((int)cbData);
            if (!CryptMsgGetParam(hMsg, CmsgSignerCertInfoParam, 0, pCertInfo, ref cbData))
                return null;

            pCertContext = CertFindCertificateInStore(
                hStore,
                X509AsnEncoding | Pkcs7AsnEncoding,
                0,
                CertFindSubjectCert,
                pCertInfo,
                IntPtr.Zero);
            if (pCertContext == IntPtr.Zero)
                return null;

            using var cert = new X509Certificate2(pCertContext);
            return cert.Subject;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (pCertContext != IntPtr.Zero) CertFreeCertificateContext(pCertContext);
            if (pCertInfo != IntPtr.Zero) Marshal.FreeHGlobal(pCertInfo);
            if (hMsg != IntPtr.Zero) CryptMsgClose(hMsg);
            if (hStore != IntPtr.Zero) CertCloseStore(hStore, 0);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustFileInfo
    {
        public uint cbStruct;
        public IntPtr pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustData
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = true)]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, ref WinTrustData pWVTData);

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CryptQueryObject(
        int dwObjectType,
        [MarshalAs(UnmanagedType.LPWStr)] string pvObject,
        int dwExpectedContentTypeFlags,
        int dwExpectedFormatTypeFlags,
        int dwFlags,
        out int pdwMsgAndCertEncodingType,
        out int pdwContentType,
        out int pdwFormatType,
        out IntPtr phCertStore,
        out IntPtr phMsg,
        IntPtr ppvContext);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptMsgGetParam(
        IntPtr hCryptMsg,
        int dwParamType,
        int dwIndex,
        IntPtr pvData,
        ref uint pcbData);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern IntPtr CertFindCertificateInStore(
        IntPtr hCertStore,
        uint dwCertEncodingType,
        uint dwFindFlags,
        uint dwFindType,
        IntPtr pvFindPara,
        IntPtr pPrevCertContext);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CertFreeCertificateContext(IntPtr pCertContext);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptMsgClose(IntPtr hCryptMsg);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CertCloseStore(IntPtr hCertStore, uint dwFlags);
}
