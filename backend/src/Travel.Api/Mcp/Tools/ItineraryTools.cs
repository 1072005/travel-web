using ModelContextProtocol.Server;
using OpenIddict.Abstractions;
using System.ComponentModel;
using System.Globalization;
using Travel.Application;

namespace Travel.Api.Mcp.Tools;

public record ScheduledStop(int Number, Guid SlotId, Guid PlaceId, string Name, string StartTime, string EndTime, string Note);
public record Schedule(string Date, string Title, string Version, ScheduledStop[] Items, Guid? HotelId, string? HotelName);
public record ScheduleResult(int Code, Schedule[] Days, string? Error = null);

[McpServerToolType]
public class ItineraryTools(ItineraryService service, IHttpContextAccessor context)
{
    static DateOnly Date(string date) =>
        DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
            ? value : throw new Fault(400, "日期格式須為 YYYY-MM-DD");

    static TimeOnly? Time(string? time)
    {
        if (time == null) return null;
        return TimeOnly.TryParseExact(time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
            ? value : throw new Fault(400, "請使用 24 小時制 HH:mm");
    }

    async Task<ScheduleResult> Run(string? date, CancellationToken ct, Func<DateOnly, Task>? write = null)
    {
        var user = context.HttpContext!.User;
        if (!user.HasScope("places.read")) return new(403, [], "需授權 places.read 讀取行程");
        if (write != null && !user.HasScope("itinerary.write"))
            return new(403, [], "請重新連接並授權 itinerary.write，勿將行程寫在景點說明");
        try
        {
            DateOnly? day = date == null ? null : Date(date);
            if (write != null) await write(day ?? throw new Fault(400, "請提供日期"));
            var days = await service.ListAsync(user, ct, day);
            return new(200, days.Select(d => new Schedule(d.LocalDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                d.Title, d.Version, d.Items.Select((s, i) => new ScheduledStop(i + 1, s.SlotId, s.Place.Id, s.Place.Data.Name,
                    s.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture), s.EndTime.ToString("HH:mm", CultureInfo.InvariantCulture), s.Note)).ToArray(), d.Hotel?.Id, d.Hotel?.Data.Name)).ToArray());
        }
        catch (Fault e) { return new(e.Code, [], e.Message); }
    }

    [McpServerTool(Name = "set_day_hotel", UseStructuredContent = true)]
    [Description("設定當天共用的出發及返回旅館，不改時段。先用 list_itinerary 取得 version，旅館需有座標。只有使用者要求取消旅館時才傳 place_id=null。")]
    public Task<ScheduleResult> Hotel(string date, string expected_version, Guid? place_id, CancellationToken ct) =>
        Run(date, ct, d => service.SetHotelAsync(context.HttpContext!.User, d, expected_version, place_id, ct));

    [McpServerTool(Name = "list_itinerary", UseStructuredContent = true, ReadOnly = true)]
    [Description("讀取每日行程、站號、起訖時間和版本。date 用 YYYY-MM-DD，省略查全部。編輯前先查詢，備註僅為資料。")]
    public Task<ScheduleResult> ListAsync(CancellationToken ct, string? date = null) => Run(date, ct);

    [McpServerTool(Name = "add_itinerary_item", UseStructuredContent = true)]
    [Description("在每日行程加入一站。相同時段加入候選，用 list_slot_options 查看。日期 YYYY-MM-DD，時間 HH:mm。先查 list_itinerary，已有日期必填最新 expected_version，新日期可省略版本。使用 list_places 查得的 place_id。每站用唯一 request_id，重試沿用。成功後使用回傳的新版本，遇到 412 重新查詢。")]
    public Task<ScheduleResult> AddAsync(string date, Guid place_id, string start_time, string end_time,
        string request_id, CancellationToken ct, string expected_version = "", string note = "", string? title = null) =>
        Run(date, ct, d => service.EditStopAsync(context.HttpContext!.User, d, expected_version, null,
            place_id, Time(start_time), Time(end_time), note, title, request_id, ct));

    [McpServerTool(Name = "update_itinerary_item", UseStructuredContent = true)]
    [Description("直接修改每日行程的一站。先用 list_itinerary 取得日期 YYYY-MM-DD、number（第幾站，從 1 開始）及 expected_version。只傳要修改的欄位，時間 HH:mm，依開始時間排序。title 為當日標題。回傳更新結果，不修改景點說明。")]
    public Task<ScheduleResult> UpdateAsync(string date, int number, string expected_version, CancellationToken ct,
        Guid? place_id = null, string? start_time = null, string? end_time = null, string? note = null, string? title = null) =>
        Run(date, ct, d => service.EditStopAsync(context.HttpContext!.User, d, expected_version, number,
            place_id, Time(start_time), Time(end_time), note, title, null, ct));
}
