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

		/// <summary>
		/// Get list of all sheets (tabs) in the spreadsheet
		/// </summary>
		/// <param name="sheetIdOverride">Optional override for different spreadsheet</param>
		/// <returns>List of sheet information including titles and IDs</returns>
		public async Task<List<SheetInfo>> GetSheetsListAsync(string? sheetIdOverride = null)
		{
			var sheetId = sheetIdOverride ?? _defaultSheetId;
			var req = _svc.Spreadsheets.Get(sheetId);
			req.Fields = "sheets(properties(sheetId,title,gridProperties))";
			
			var spreadsheet = await req.ExecuteAsync();
			
			var sheets = new List<SheetInfo>();
			if (spreadsheet.Sheets != null)
			{
				foreach (var sheet in spreadsheet.Sheets)
				{
					if (sheet.Properties != null)
					{
						sheets.Add(new SheetInfo(
							SheetId: sheet.Properties.SheetId ?? 0,
							Title: sheet.Properties.Title ?? "Unknown",
							RowCount: sheet.Properties.GridProperties?.RowCount ?? 0,
							ColumnCount: sheet.Properties.GridProperties?.ColumnCount ?? 0
						));
					}
				}
			}
			
			return sheets;
		}

		/// <summary>
		/// Get all values from a specific sheet for AI analysis
		/// </summary>
		/// <param name="sheetName">Name of the sheet/tab to read</param>
		/// <param name="sheetIdOverride">Optional override for different spreadsheet</param>
		/// <returns>Sheet data with metadata</returns>
		public async Task<SheetData> GetSheetDataAsync(string sheetName, string? sheetIdOverride = null)
		{
			var sheetId = sheetIdOverride ?? _defaultSheetId;
			
			// Get sheet properties first
			var spreadsheetReq = _svc.Spreadsheets.Get(sheetId);
			spreadsheetReq.Fields = "sheets(properties(sheetId,title,gridProperties))";
			var spreadsheet = await spreadsheetReq.ExecuteAsync();
			
			var targetSheet = spreadsheet.Sheets?.FirstOrDefault(s => 
				string.Equals(s.Properties?.Title, sheetName, StringComparison.OrdinalIgnoreCase));
				
			if (targetSheet?.Properties == null)
			{
				throw new ArgumentException($"Sheet '{sheetName}' not found in spreadsheet");
			}

			// Read all data from the sheet
			var range = $"'{sheetName}'!A:ZZ"; // Read all columns up to ZZ
			var valuesReq = _svc.Spreadsheets.Values.Get(sheetId, range);
			valuesReq.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.UNFORMATTEDVALUE;
			
			var valuesResponse = await valuesReq.ExecuteAsync();
			
			var rows = new List<List<object>>();
			if (valuesResponse.Values != null)
			{
				foreach (var row in valuesResponse.Values)
				{
					rows.Add(row.ToList());
				}
			}

			return new SheetData(
				SheetName: sheetName,
				SheetId: targetSheet.Properties.SheetId ?? 0,
				RowCount: targetSheet.Properties.GridProperties?.RowCount ?? 0,
				ColumnCount: targetSheet.Properties.GridProperties?.ColumnCount ?? 0,
				Data: rows,
				Range: range,
				LastUpdated: DateTime.UtcNow
			);
		}

		/// <summary>
		/// Update a specific cell with both value and note
		/// </summary>
		/// <param name="cellA1">A1 notation for the cell (e.g., "Sheet1!B2")</param>
		/// <param name="value">Value to set in the cell</param>
		/// <param name="note">Optional note/comment to add to the cell</param>
		/// <param name="sheetIdOverride">Optional override for different spreadsheet</param>
		public async Task UpdateCellWithNoteAsync(string cellA1, object value, string? note = null, string? sheetIdOverride = null)
		{
			var sheetId = sheetIdOverride ?? _defaultSheetId;
			
			// First update the cell value
			var valueRange = new ValueRange { Values = new List<IList<object>> { new List<object> { value } } };
			var updateReq = _svc.Spreadsheets.Values.Update(valueRange, sheetId, cellA1);
			updateReq.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
			await updateReq.ExecuteAsync();

			// Add note if provided
			if (!string.IsNullOrWhiteSpace(note))
			{
				await AddCellNoteAsync(cellA1, note, sheetIdOverride);
			}
		}

		/// <summary>
		/// Add a note/comment to a specific cell
		/// </summary>
		/// <param name="cellA1">A1 notation for the cell</param>
		/// <param name="note">Note text to add</param>
		/// <param name="sheetIdOverride">Optional override for different spreadsheet</param>
		public async Task AddCellNoteAsync(string cellA1, string note, string? sheetIdOverride = null)
		{
			var sheetId = sheetIdOverride ?? _defaultSheetId;
			
			// Parse the cell reference to get sheet name and coordinates
			var (sheetName, row, col) = ParseCellReference(cellA1);
			
			// Get the sheet ID from the sheet name
			var sheets = await GetSheetsListAsync(sheetIdOverride);
			var targetSheet = sheets.FirstOrDefault(s => 
				string.Equals(s.Title, sheetName, StringComparison.OrdinalIgnoreCase));
				
			if (targetSheet == null)
			{
				throw new ArgumentException($"Sheet '{sheetName}' not found");
			}

			// Create a note using batch update
			var requests = new List<Request>
			{
				new Request
				{
					UpdateCells = new UpdateCellsRequest
					{
						Start = new GridCoordinate
						{
							SheetId = targetSheet.SheetId,
							RowIndex = row,
							ColumnIndex = col
						},
						Rows = new List<RowData>
						{
							new RowData
							{
								Values = new List<CellData>
								{
									new CellData
									{
										Note = note
									}
								}
							}
						},
						Fields = "note"
					}
				}
			};

			var batchUpdateRequest = new BatchUpdateSpreadsheetRequest
			{
				Requests = requests
			};

			var batchReq = _svc.Spreadsheets.BatchUpdate(batchUpdateRequest, sheetId);
			await batchReq.ExecuteAsync();
		}

		/// <summary>
		/// Parse A1 notation to extract sheet name and coordinates
		/// </summary>
		private (string sheetName, int row, int col) ParseCellReference(string cellA1)
		{
			// Handle formats like "Sheet1!B2" or just "B2"
			string sheetName = "";
			string cellRef = cellA1;
			
			if (cellA1.Contains('!'))
			{
				var parts = cellA1.Split('!');
				sheetName = parts[0].Trim('\''); // Remove quotes if present
				cellRef = parts[1];
			}

			// Parse column letters (A, B, ..., Z, AA, AB, etc.)
			int col = 0;
			int i = 0;
			while (i < cellRef.Length && char.IsLetter(cellRef[i]))
			{
				col = col * 26 + (char.ToUpper(cellRef[i]) - 'A' + 1);
				i++;
			}
			col--; // Convert to 0-based index

			// Parse row number
			var rowStr = cellRef.Substring(i);
			if (!int.TryParse(rowStr, out int row))
			{
				throw new ArgumentException($"Invalid cell reference: {cellA1}");
			}
			row--; // Convert to 0-based index

			return (sheetName, row, col);
		}
	}

	/// <summary>
	/// Information about a sheet/tab in the spreadsheet
	/// </summary>
	public sealed record SheetInfo(
		int SheetId,
		string Title,
		int RowCount,
		int ColumnCount
	);

	/// <summary>
	/// Complete data from a sheet for AI analysis
	/// </summary>
	public sealed record SheetData(
		string SheetName,
		int SheetId,
		int RowCount,
		int ColumnCount,
		List<List<object>> Data,
		string Range,
		DateTime LastUpdated
	);
}
