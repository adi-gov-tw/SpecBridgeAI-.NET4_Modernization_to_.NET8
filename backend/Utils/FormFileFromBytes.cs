using Microsoft.AspNetCore.Http;

namespace CodeUpdateAIBackEnd.Utils
{
    public class FormFileFromBytes : IFormFile
    {
        private readonly byte[] _data;
        private readonly string _name;
        private readonly string _fileName;
        private readonly string _contentType;

        public FormFileFromBytes(byte[] data, string fileName, string contentType)
        {
            _data = data;
            _name = fileName;
            _fileName = fileName;
            _contentType = contentType;
        }

        public string ContentType => _contentType;
        public string ContentDisposition => $"form-data; name=\"{_name}\"; filename=\"{_fileName}\"";
        public IHeaderDictionary Headers => new HeaderDictionary();
        public long Length => _data.Length;
        public string Name => _name;
        public string FileName => _fileName;

        public void CopyTo(Stream target)
        {
            target.Write(_data, 0, _data.Length);
        }

        public async Task CopyToAsync(Stream target, CancellationToken cancellationToken = default)
        {
            await target.WriteAsync(_data, 0, _data.Length, cancellationToken);
        }

        public Stream OpenReadStream()
        {
            return new MemoryStream(_data);
        }
    }
}
