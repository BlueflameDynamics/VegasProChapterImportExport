using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Newtonsoft.Json;
using System.Windows.Forms;
using ScriptPortal.Vegas;

// Custom Vegas Pro Script
// Based upon original:
// at: https://github.com/HimmDawg/VegasChapterImportFromObs
// Original version only works reliably on OBS-generated MP4 files
// where time_base = 1/1000.
// Created 2026/11/22 by Randy Turner
// Version 1.1 for Vegas Pro 23 or later
// Imports MP4/M4V chapters as titled Vegas Project Markers
// using FFProbe chapter metadata.
// This version extends the original implementation by honoring
// the FFProbe time_base value when calculating marker positions,
// allowing chapter imports from a wider variety of MP4/M4V files.
// Requires FFProbe to be installed and available in the system PATH.
// FFProbe is distributed as part of the FFmpeg project at:
// https://ffmpeg.org/download.html
//
// Newtonsoft.Json is intentionally used instead of System.Text.Json.
//
// Vegas Pro scripting executes inside the host application's .NET
// environment and does not provide control over assembly binding
// redirects or dependency resolution.
//
// Testing with System.Text.Json produced the following runtime error:
//
//     System.IO.FileLoadException:
//     Could not load file or assembly
//     'System.Memory, Version=4.0.1.1'
//
//     The located assembly's manifest definition does not
//     match the assembly reference.
//
//     HRESULT: 0x80131040
//
// Vegas Pro scripting executes inside the host application's
// .NET environment and does not provide control over assembly
// binding redirects or dependency resolution.
//
// The CLR located a System.Memory assembly, but its manifest
// did not satisfy the assembly reference required by the
// available System.Text.Json implementation. Because assembly
// binding is controlled by the host application, the script
// cannot reliably resolve the mismatch.
//
// Newtonsoft.Json avoids this dependency issue in the Vegas
// scripting environment and has proven reliable across
// tested Vegas Pro versions.

// Newtonsoft.Json has no such dependency issue in the Vegas
// scripting environment and has proven reliable across
// tested Vegas Pro versions.
//
// Because the JSON returned by FFProbe is small and simple, the
// reliability and compatibility of Newtonsoft.Json outweigh any
// potential performance advantages of System.Text.Json.
//
// Future maintainers:
// Do not replace Newtonsoft.Json with System.Text.Json without first
// verifying compatibility with the specific Vegas Pro version and its
// loaded .NET assemblies.

public class EntryPoint
{
	Vegas _myVegas;

	public void FromVegas(Vegas vegas)
	{
		_myVegas = vegas;
		Media[] media = _myVegas.Project.MediaPool.GetSelectedMedia();
		string msg = "Please select one mp4/m4v file in project media.";

		if (media.Length != 1)
		{
			MessageBox.Show(msg);
			return;
		}

		string mediaFile = media[0].FilePath;

		if (!IsMp4File(mediaFile))
		{
			MessageBox.Show(msg);
			return;
		}

		ChapterList chapters = GetChaptersFromMetadata(mediaFile);

		if (chapters.Count == 0)
		{
			MessageBox.Show("No chapters found.");
			return;
		}

		Marker[] markers = ChaptersToMarkers(chapters);
		foreach (Marker marker in markers)
		{
			_myVegas.Project.Markers.Add(marker);
		}

		MessageBox.Show(markers.Length + " markers added.");
	}

	private bool IsMp4File(string mediaFile)
	{
		bool rv = Path.GetExtension(mediaFile).Equals(".mp4", StringComparison.OrdinalIgnoreCase);
		if (rv == true){ return rv; }
		else
		{
			rv = Path.GetExtension(mediaFile).Equals(".m4v", StringComparison.OrdinalIgnoreCase);
			return rv;
		}
	}

	private ChapterList GetChaptersFromMetadata(string filePath)
	{
		string metadata = RunFFProbe(filePath);
		if (!string.IsNullOrEmpty(metadata))
		{
			return JsonConvert.DeserializeObject<ChapterList>(metadata);
		}
		else
		{
			return new ChapterList();
		}
	}

	private string RunFFProbe(string videoFilePath)
	{
		Process process = new Process();
		process.StartInfo.FileName = "ffprobe";
		process.StartInfo.Arguments = "-i \"" + videoFilePath + "\" -print_format json -show_chapters -loglevel error";
		process.StartInfo.RedirectStandardOutput = true;
		process.StartInfo.UseShellExecute = false;
		process.StartInfo.CreateNoWindow = true;
		process.Start();
		string output = process.StandardOutput.ReadToEnd();
		process.WaitForExit();
		return output;
	}

	private Marker[] ChaptersToMarkers(ChapterList chapters)
	{
		Marker[] result = new Marker[chapters.Count];
		for (int i = 0; i < chapters.Count; i++)
		{
			Chapter chapter = chapters[i];
			long d = Convert.ToInt64(chapter.time_base.Substring(2));
			long startMs = ((chapter.start/d)*1000);
			Timecode position = Timecode.FromMilliseconds(startMs);
			Marker marker = new Marker(position, chapter.tags["title"]);
			result[i] = marker;
		}
		return result;
	}
}

public class ChapterList
{
	private Chapter[] _chapters = Array.Empty<Chapter>();
	public Chapter[] chapters
	{
		get {return _chapters;}
		set {_chapters = value;}
	}
	public int Count
	{
		get {return chapters.Length;}
	}
	public Chapter this[int index]
	{
		get {return chapters[index];}
	}
}

public class Chapter
{
	private int _id;
	private long _start;
	private string _time_base;
	private Dictionary<string, string> _tags = new Dictionary<string, string>();
	
	public int id
	{
		get {return _id;}
		set {_id = value;}
	}
	public long start
	{
		get {return _start;}
		set {_start = value;}
	}
	public string time_base
	{
		get { return _time_base; }
		set { _time_base = value; }
	}
	public Dictionary<string, string> tags
	{
		get {return _tags;}
		set {_tags = value;}
	}
}