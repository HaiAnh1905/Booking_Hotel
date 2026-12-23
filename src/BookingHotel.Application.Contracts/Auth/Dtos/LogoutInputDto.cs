namespace BookingHotel.Auth.Dtos;

public class LogoutInputDto
{
    /// <summary>
    /// Nếu true, thu hồi toàn bộ phiên đăng nhập trên mọi thiết bị của tài khoản hiện tại.
    /// Mặc định false (chỉ thu hồi phiên tương ứng Cookie hiện tại).
    /// </summary>
    public bool RevokeAllSessions { get; set; }
}
