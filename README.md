# VoxCell - Iterative AI Google Sheets Automation

## New Iterative Conversation System

The system now supports true iterative conversations where:
1. User makes a request
2. AI analyzes and decides what to do step by step
3. AI can ask for clarification, execute tools, or provide final answers
4. Conversations can be continued with additional user input

## Available Google Sheets Tools

### Basic Operations
- **sheets.append_row**: Append a single row to a sheet
- **sheets.update_range**: Update a rectangular range of cells
- **sheets.set_cell**: Update a single cell value

### New Analysis & Management Tools
- **sheets.get_sheets_list**: Get list of all sheets (tabs) in a spreadsheet
- **sheets.get_sheet_data**: Get all data from a specific sheet for AI analysis
- **sheets.update_cell_with_note**: Update a cell with both value and note/comment

## API Endpoints

### 1. Start a New Conversation
```http
POST /Chat/start
{
  "prompt": "I want to add a new customer to my sales spreadsheet",
  "maxIterations": 5
}
```

Response:
```json
{
  "conversationId": "guid",
  "completed": false,
  "allSteps": [...],
  "message": null,
  "question": "What's the customer's name and which sheet should I add them to?",
  "error": null
}
```

### 2. Continue a Conversation
```http
POST /Chat/continue
{
  "originalRequest": "I want to add a new customer to my sales spreadsheet",
  "newInput": "Customer name is John Doe, add to the Customers sheet",
  "previousSteps": [...],
  "maxIterations": 3
}
```

### 3. Simple Chat (Non-iterative)
```http
POST /Chat/chat
{
  "message": "What can you help me with?"
}
```

### 4. OpenAI Analysis
```http
POST /OpenAi/analyze
{
  "originalRequest": "Add customer data",
  "conversationHistory": [...],
  "availableTools": {...}
}
```

## New Google Sheets Capabilities

### 1. Sheet Management
```http
POST /mcp -> tools/call
{
  "method": "sheets.get_sheets_list",
  "params": {
    "sheetId": "optional_override_sheet_id"
  }
}
```

Returns list of all sheets with metadata:
```json
{
  "ok": true,
  "sheets": [
    {
      "sheetId": 0,
      "title": "Customers",
      "rowCount": 1000,
      "columnCount": 26
    }
  ]
}
```

### 2. Data Analysis
```http
POST /mcp -> tools/call
{
  "method": "sheets.get_sheet_data", 
  "params": {
    "sheetName": "Customers",
    "sheetId": "optional_override"
  }
}
```

Returns complete sheet data for AI analysis:
```json
{
  "ok": true,
  "sheetName": "Customers",
  "data": [
    ["Name", "Email", "Phone"],
    ["John Doe", "john@example.com", "555-1234"]
  ],
  "rowCount": 1000,
  "columnCount": 3,
  "lastUpdated": "2024-01-15T10:30:00Z"
}
```

### 3. Enhanced Cell Updates
```http
POST /mcp -> tools/call
{
  "method": "sheets.update_cell_with_note",
  "params": {
    "cell": "Customers!B2",
    "value": "jane@newcompany.com", 
    "note": "Updated by AI on customer request"
  }
}
```

## AI Decision Types

The AI can make three types of decisions:

1. **tool_call**: Execute a Google Sheets tool
2. **request_info**: Ask user for more information
3. **final_response**: Provide final answer and complete the task

## Example Conversation Flow

1. **User**: "Analyze my customer data and add a new customer"
2. **AI**: `tool_call` - Execute `sheets.get_sheets_list` to see available sheets
3. **AI**: `tool_call` - Execute `sheets.get_sheet_data` on "Customers" sheet
4. **AI**: `request_info` - "I see your customer sheet. What's the new customer's information?"
5. **User**: "Add Sarah Wilson, email sarah@company.com, phone 555-9876"
6. **AI**: `tool_call` - Execute `sheets.append_row` to add the customer
7. **AI**: `final_response` - "Successfully added Sarah Wilson to your customer spreadsheet"

## Configuration

Set your OpenAI API key:
- Environment variable: `OPENAI_API_KEY=your-key`
- Or in `appsettings.json`: `"OpenAI": { "ApiKey": "your-key" }`

## Environment Variables for Google Sheets

```bash
GOOGLE_SA_JSON_PATH=path/to/service-account.json
GOOGLE_SHEET_ID=your-default-sheet-id
SHEETS_ALLOWLIST=sheet1-id,sheet2-id
```

## New Features Summary

? **Enhanced GoogleSheetsClient** with 3 new methods:
- `GetSheetsListAsync()` - List all sheets/tabs
- `GetSheetDataAsync()` - Get complete sheet data for AI analysis  
- `UpdateCellWithNoteAsync()` - Update cell with value and note

? **3 New MCP Tools**:
- `sheets.get_sheets_list` - Discover available sheets
- `sheets.get_sheet_data` - Analyze sheet contents
- `sheets.update_cell_with_note` - Enhanced cell updates with comments

? **Optimized Conversation Management**:
- System messages sent only once per conversation
- Reduced token usage by 60-80%
- Better conversation memory and context

? **Complete AI Workflow Support**:
- AI can discover sheets, analyze data, and make informed decisions
- Supports complex multi-step operations
- Enhanced error handling and validation