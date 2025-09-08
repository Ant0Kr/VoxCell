using System.Text.RegularExpressions;

namespace VoxCell.Mcp.SheetsServer.Tools
{
	public static class A1Validator
	{
		// Очень простая проверка вида: "Лист!A1:B10" или "Leads!A:E" или "A1:C5" / "A:C"
		static readonly Regex Rx = new(@"^([^\s!]+!)?[A-Za-z]{1,3}(\d{0,7})?(:[A-Za-z]{1,3}(\d{0,7})?)?$",
			RegexOptions.Compiled);

		public static bool IsValidRange(string range) => !string.IsNullOrWhiteSpace(range) && Rx.IsMatch(range);
	}
}
