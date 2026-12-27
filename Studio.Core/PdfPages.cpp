// Local, out-of-process PDF rasterizer for Windows. No UI, network requests,
// plug-ins or fallbacks. Presenter Studio owns the new output directory.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Storage.h>
#include <winrt/Windows.Storage.Streams.h>
#include <winrt/Windows.Data.Pdf.h>
#include <winrt/Windows.Graphics.Imaging.h>
#include <algorithm>
#include <cmath>
#include <cstdio>
#include <string>
#include <vector>
using namespace winrt;
using namespace Windows::Storage;
using namespace Windows::Storage::Streams;
using namespace Windows::Data::Pdf;

static void write_new(std::wstring const& path, std::vector<uint8_t> const& image) {
    HANDLE file = CreateFileW(path.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_NEW, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (file == INVALID_HANDLE_VALUE) throw_last_error();
    DWORD count = 0;
    const auto ok = WriteFile(file, image.data(), static_cast<DWORD>(image.size()), &count, nullptr);
    if (!CloseHandle(file) || !ok || count != image.size()) throw hresult_error(E_FAIL);
}
static int convert(wchar_t const* source, wchar_t const* destination) {
    const auto file = StorageFile::GetFileFromPathAsync(source).get();
    const auto document = PdfDocument::LoadFromFileAsync(file).get();
    if (document.IsPasswordProtected()) return 2;
    const auto total = document.PageCount();
    if (total < 1 || total > 200) return 3;
    uint64_t produced = 0;
    for (uint32_t i = 0; i < total; ++i) {
        auto page = document.GetPage(i);
        const auto size = page.Size();
        if (!std::isfinite(size.Width) || !std::isfinite(size.Height) || size.Width <= 0 || size.Height <= 0) return 4;
        const double scale = 1920.0 / std::max(size.Width, size.Height);
        PdfPageRenderOptions options;
        options.DestinationWidth(std::max(1L, std::lround(size.Width * scale)));
        options.DestinationHeight(std::max(1L, std::lround(size.Height * scale)));
        options.BitmapEncoderId(Windows::Graphics::Imaging::BitmapEncoder::PngEncoderId());
        InMemoryRandomAccessStream stream;
        page.RenderToStreamAsync(stream, options).get();
        page.Close();
        auto length = stream.Size();
        if (length < 32 || length > 20000000 || (produced += length) > 500000000) return 5;
        DataReader reader(stream.GetInputStreamAt(0));
        if (reader.LoadAsync(static_cast<uint32_t>(length)).get() != length) return 6;
        std::vector<uint8_t> bytes(static_cast<size_t>(length));
        reader.ReadBytes(bytes);
        write_new(std::wstring(destination) + L"\\page-" + std::to_wstring(i + 1) + L".png", bytes);
    }
    // Flush the redirected page report before WinRT and shared CRT teardown.
    if (std::printf("Pages: %u\n", total) < 0 || std::fflush(stdout) != 0) return 8;
    return 0;
}
int wmain(int argc, wchar_t** argv) {
    if (argc != 3) return 1;
    try {
        init_apartment(apartment_type::multi_threaded);
        return convert(argv[1], argv[2]);
    } catch (hresult_error const& ex) {
        std::fprintf(stderr, "Windows PDF error 0x%08X\n", static_cast<unsigned>(ex.code().value));
    } catch (...) {}
    return 7;
}
