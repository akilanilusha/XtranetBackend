using System;
using System.Collections.Generic;

namespace IdentityService.Controllers.Dto.UserManage
{
    public class PaginatedUsersResponse
    {
        public List<UsersResponse> Items { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public bool HasPrevious { get; set; }
        public bool HasNext { get; set; }

        public PaginatedUsersResponse(List<UsersResponse> items, int totalCount, int page, int pageSize)
        {
            Items = items ?? new List<UsersResponse>();
            TotalCount = totalCount;
            Page = page;
            PageSize = pageSize;
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            HasPrevious = page > 1;
            HasNext = page < TotalPages;
        }
    }
}