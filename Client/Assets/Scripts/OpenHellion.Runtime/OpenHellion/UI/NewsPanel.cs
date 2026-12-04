// NewsPanel.cs
//
// Copyright (C) 2026, OpenHellion contributors
//
// SPDX-License-Identifier: GPL-3.0-or-later
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using ZeroGravity;

namespace OpenHellion.UI
{
	public class NewsPanel : MonoBehaviour
	{
		private const string ReleasesPageUrl = "https://github.com/OpenHellion/OpenHellion/releases";

		private const string ReleasesFeedUrl = ReleasesPageUrl + ".atom";

		private static readonly XNamespace AtomNamespace = "http://www.w3.org/2005/Atom";

		public TextMeshProUGUI Heading;

		public TextMeshProUGUI PostTime;

		public TextMeshProUGUI Body;

		private string _readMoreUrl = ReleasesPageUrl;

		private CancellationTokenSource _loadingLatestRelease;

		private void OnDisable()
		{
			_loadingLatestRelease?.Cancel();
			_loadingLatestRelease = null;
		}

		public void Open()
		{
			gameObject.SetActive(true);
			_loadingLatestRelease?.Cancel();
			_loadingLatestRelease = new CancellationTokenSource();
			ShowLatestRelease(_loadingLatestRelease.Token).Forget();
		}

		public void Close()
		{
			gameObject.SetActive(false);
		}

		public void OpenInBrowser()
		{
			Application.OpenURL(_readMoreUrl);
		}

		private async UniTaskVoid ShowLatestRelease(CancellationToken cancellationToken)
		{
			Heading.text = string.Empty;
			PostTime.text = string.Empty;
			Body.text = string.Empty;
			_readMoreUrl = ReleasesPageUrl;

			using UnityWebRequest request = UnityWebRequest.Get(ReleasesFeedUrl);
			try
			{
				await request.SendWebRequest().WithCancellation(cancellationToken);
			}
			catch (UnityWebRequestException)
			{
				Heading.text = Localization.NewsUnavailable;
				return;
			}

			XElement latestRelease = XDocument.Parse(request.downloadHandler.text).Root?.Element(AtomNamespace + "entry");
			if (latestRelease is null)
			{
				Heading.text = Localization.NewsEmpty;
				return;
			}

			string releaseNotesHtml = (string)latestRelease.Element(AtomNamespace + "content") ?? string.Empty;
			string releaseNotesWithLineBreaks = Regex.Replace(releaseNotesHtml, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
			string releaseNotesWithListItems = Regex.Replace(releaseNotesWithLineBreaks, @"<li[^>]*>", "- ", RegexOptions.IgnoreCase);
			string releaseNotesWithoutTags = Regex.Replace(releaseNotesWithListItems, "<[^>]*>", string.Empty);
			string releaseNotes = Regex.Replace(WebUtility.HtmlDecode(releaseNotesWithoutTags), @"\n{3,}", "\n\n").Trim();

			Heading.text = (string)latestRelease.Element(AtomNamespace + "title");
			PostTime.text = ((DateTimeOffset)latestRelease.Element(AtomNamespace + "updated")).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			Body.text = releaseNotes;
			_readMoreUrl = (string)latestRelease.Element(AtomNamespace + "link")?.Attribute("href") ?? ReleasesPageUrl;
		}
	}
}
