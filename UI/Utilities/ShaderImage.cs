using System;
using System.IO;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace Mesen.Utilities;

// Keep lookup textures independent of the UI platform and preserve unpremultiplied RGBA.
internal static class ShaderImage
{
	internal sealed record Pixels(int Width, int Height, byte[] Rgba);
	public static Pixels Load(string path, int maxDimension)
	{
		FileInfo file = new(path);
		if(!file.Exists || file.Length > 128L * 1024 * 1024) throw new InvalidDataException("보조 이미지가 없거나 128 MiB 제한을 초과했습니다: " + path);
		if(Path.GetExtension(path).Equals(".tga", StringComparison.OrdinalIgnoreCase)) return ReadTga(File.ReadAllBytes(path), maxDimension);
		using SKCodec? codec = SKCodec.Create(path);
		if(codec == null) throw new InvalidDataException("보조 이미지 형식을 읽을 수 없습니다: " + path);
		ValidateSize(codec.Info.Width, codec.Info.Height, maxDimension);
		SKImageInfo info = new(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
		using SKBitmap bitmap = new(info);
		SKCodecResult result = codec.GetPixels(info, bitmap.GetPixels());
		if(result != SKCodecResult.Success) throw new InvalidDataException("보조 이미지가 손상되었습니다: " + path);
		byte[] rgba = new byte[checked(info.Width * info.Height * 4)];
		for(int y = 0; y < info.Height; y++) Marshal.Copy(bitmap.GetPixels() + y * bitmap.RowBytes, rgba, y * info.Width * 4, info.Width * 4);
		return new(info.Width, info.Height, rgba);
	}
	private static void ValidateSize(int width, int height, int maxDimension)
	{
		if(width < 1 || height < 1 || width > maxDimension || height > maxDimension || (long)width * height > 32L * 1024 * 1024)
			throw new InvalidDataException("보조 이미지 크기가 GPU 또는 메모리 한계를 초과했습니다.");
	}
	private static Pixels ReadTga(byte[] data, int maxDimension)
	{
		if(data.Length < 18) throw new InvalidDataException("TGA 헤더가 손상되었습니다.");
		int type = data[2], width = data[12] | data[13] << 8, height = data[14] | data[15] << 8, bits = data[16];
		ValidateSize(width, height, maxDimension);
		bool grey = type is 3 or 11, rle = type is 10 or 11;
		if(data[1] != 0 || type is not (2 or 3 or 10 or 11) || (grey ? bits != 8 : bits is not (24 or 32)))
			throw new InvalidDataException("TGA는 8비트 회색 또는 24/32비트 RGB 형식을 지원합니다.");
		int stride = bits / 8, offset = 18 + data[0], count = checked(width * height), index = 0;
		byte[] output = new byte[checked(count * 4)];
		void Pixel(int source)
		{
			if(source < 0 || source + stride > data.Length || index >= count) throw new InvalidDataException("TGA 픽셀 데이터가 손상되었습니다.");
			int x = index % width, y = index / width;
			if((data[17] & 0x10) != 0) x = width - x - 1;
			if((data[17] & 0x20) == 0) y = height - y - 1;
			int dst = (y * width + x) * 4;
			output[dst] = grey ? data[source] : data[source + 2];
			output[dst + 1] = grey ? data[source] : data[source + 1];
			output[dst + 2] = data[source];
			output[dst + 3] = bits == 32 ? data[source + 3] : (byte)255;
			index++;
		}
		while(index < count) {
			if(!rle) { Pixel(offset); offset += stride; continue; }
			if(offset >= data.Length) throw new InvalidDataException("TGA 압축 데이터가 손상되었습니다.");
			int packet = data[offset++], length = (packet & 127) + 1;
			if(length > count - index) throw new InvalidDataException("TGA 압축 길이가 이미지 크기를 벗어납니다.");
			for(int i = 0; i < length; i++) { Pixel(offset); if((packet & 128) == 0) offset += stride; }
			if((packet & 128) != 0) offset += stride;
		}
		return new(width, height, output);
	}
}
