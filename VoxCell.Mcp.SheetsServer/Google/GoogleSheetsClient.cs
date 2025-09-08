using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;

namespace VoxCell.Mcp.SheetsServer.Google
{
	public sealed class GoogleSheetsClient
	{
		private readonly SheetsService _svc;
		private readonly string _defaultSheetId;

		public GoogleSheetsClient(string defaultSheetId, string saJsonPath)
		{
			using var fs = File.OpenRead(saJsonPath);
			var cred = GoogleCredential.FromStream(fs)
				.CreateScoped(SheetsService.Scope.Spreadsheets, "https://www.googleapis.com/auth/drive.file");

			_svc = new SheetsService(new BaseClientService.Initializer
			{
				HttpClientInitializer = cred,
				ApplicationName = "VoxCell.MCP.Sheets"
			});

			_defaultSheetId = defaultSheetId;
		}

		public async Task AppendRowAsync(string rangeA1, IList<object> row, string? sheetIdOverride = null)
		{
			var sheetId = sheetIdOverride ?? _defaultSheetId;
			var vr = new ValueRange { Values = new List<IList<object>> { row } };
			var req = _svc.Spreadsheets.Values.Append(vr, sheetId, rangeA1);
			req.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.USERENTERED;
			await req.ExecuteAsync();
		}

		public async Task UpdateRangeAsync(string rangeA1, IList<IList<object>> values, string? sheetIdOverride = null)
		{
			var sheetId = sheetIdOverride ?? _defaultSheetId;
			var vr = new ValueRange { Values = values };
			var req = _svc.Spreadsheets.Values.Update(vr, sheetId, rangeA1);
			req.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
			await req.ExecuteAsync();
		}
	}
}
