using System;
using System.Globalization;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SteamAPI;

namespace Ozlin.MapChooser.Notice;

internal struct WorkshopNotice
{
	private ulong id;

	private int generation;

	private long nextAt;

	internal void Arm(string target, int version, long now)
	{
		id = 0uL;
		if (ulong.TryParse(target, NumberStyles.None, CultureInfo.InvariantCulture, out var result) && result != 0L)
		{
			id = result;
			generation = version;
			nextAt = now + 3000;
		}
	}

	internal ulong Due(int version, bool active, long now)
	{
		if (!active || version != generation)
		{
			id = 0uL;
			return 0uL;
		}
		if (id == 0L || now < nextAt)
		{
			return 0uL;
		}
		nextAt = now + 1000;
		return id;
	}

	internal void Consume()
	{
		id = 0uL;
	}

	internal static bool IsDownloading(uint flags)
	{
		if ((flags & 0x10) != 0)
		{
			return (flags & 2) == 0;
		}
		return false;
	}

	internal static string Message(string lang)
	{
		switch (lang?.Trim().Replace('_', '-').ToLowerInvariant())
		{
		case "schinese":
		case "zh":
		case "zh-cn":
		case "zh-sg":
		case "zh-hans":
		case "zh-hans-cn":
			return " [green][MapChooser][white] 服务器正在下载下一张工坊地图，请稍候。[default]";
		case "tchinese":
		case "zh-tw":
		case "zh-hk":
		case "zh-mo":
		case "zh-hant":
		case "zh-hant-hk":
		case "zh-hant-tw":
			return " [green][MapChooser][white] 伺服器正在下載下一張工作坊地圖，請稍候。[default]";
		case "japanese":
		case "ja":
		case "ja-jp":
			return " [green][MapChooser][white] サーバーが次のワークショップマップをダウンロード中です。しばらくお待ちください。[default]";
		case "ko":
		case "ko-kr":
		case "koreana":
		case "korean":
			return " [green][MapChooser][white] 서버에서 다음 창작마당 맵을 다운로드 중입니다. 잠시 기다려 주세요.[default]";
		default:
			return " [green][MapChooser][white] The server is downloading the next Workshop map. Please wait.[default]";
		}
	}

	internal static string ScheduledText(string original, string next, string lang)
	{
		if (string.IsNullOrWhiteSpace(next) || next.Length > 128)
		{
			return original;
		}
		int num = next.LastIndexOf('/');
		if (num >= 0)
		{
			next = next.Substring(num + 1);
		}
		if (next.Length == 0)
		{
			return original;
		}
		string text = next;
		foreach (char c in text)
		{
			bool flag = char.IsAsciiLetterOrDigit(c);
			if (!flag)
			{
				bool flag2 = ((c == '-' || c == '.' || c == '_') ? true : false);
				flag = flag2;
			}
			if (!flag)
			{
				return original;
			}
		}
		string text2;
		switch (lang?.Trim().Replace('_', '-').ToLowerInvariant())
		{
		case "schinese":
		case "zh":
		case "zh-cn":
		case "zh-sg":
		case "zh-hans":
		case "zh-hans-cn":
			text2 = "下一张地图：";
			break;
		case "tchinese":
		case "zh-tw":
		case "zh-hk":
		case "zh-mo":
		case "zh-hant":
		case "zh-hant-hk":
		case "zh-hant-tw":
			text2 = "下一張地圖：";
			break;
		case "japanese":
		case "ja":
		case "ja-jp":
			text2 = "次のマップ: ";
			break;
		case "ko":
		case "ko-kr":
		case "koreana":
		case "korean":
			text2 = "다음 맵: ";
			break;
		default:
			text2 = "Next map: ";
			break;
		}
		return original + " [default]" + text2 + "[yellow]" + next + "[default]";
	}

	internal static void SendScheduled(IPlayer player, string original, string next)
	{
		string lang = null;
		if (!string.IsNullOrWhiteSpace(next))
		{
			try
			{
				lang = player.GetClientConvarValue("cl_language");
			}
			catch
			{
			}
		}
		player.SendChat(ScheduledText(original, next, lang));
	}

	internal void Poll(ISwiftlyCore core, int version, bool active, long deadline)
	{
		long tickCount = Environment.TickCount64;
		ulong num = Due(version, active && deadline > tickCount, tickCount);
		if (num == 0L)
		{
			return;
		}
		try
		{
			if (!core.IsGameThread || !IsDownloading(SteamGameServerUGC.GetItemState(new PublishedFileId_t(num))))
			{
				return;
			}
			Consume();
			foreach (IPlayer allValidPlayer in core.PlayerManager.GetAllValidPlayers())
			{
				if (allValidPlayer != null && allValidPlayer.IsValid && !allValidPlayer.IsFakeClient)
				{
					string lang = null;
					try
					{
						lang = allValidPlayer.GetClientConvarValue("cl_language");
					}
					catch
					{
					}
					try
					{
						allValidPlayer.SendChat(Message(lang));
					}
					catch
					{
					}
				}
			}
		}
		catch
		{
			Consume();
		}
	}
}
