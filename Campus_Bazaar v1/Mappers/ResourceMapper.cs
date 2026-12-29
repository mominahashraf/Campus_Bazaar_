using System;
using System.Collections.Generic;
using System.Linq;
using CampusBazaar.DSA.Models;
using Campus_Bazaar_v1.DTOs;

namespace Campus_Bazaar_v1.Mappers
{
    public static class ResourceMapper
    {
        public static ResourceItem ToResourceItem(this ResourceResponseDto dto)
        {
            if (dto == null)
            {
                throw new ArgumentNullException(nameof(dto));
            }

            return new ResourceItem(
                id: dto.ResourceId,
                title: dto.Title ?? string.Empty,
                description: dto.Description ?? string.Empty,
                courseCode: dto.CourseCode ?? string.Empty,
                fileType: dto.FileType ?? string.Empty,
                uploaderName: dto.UploaderName ?? string.Empty)
            {
                UploadDate = dto.UploadDate,
                DownloadCount = (int)Math.Min(dto.DownloadCount, int.MaxValue)
            };
        }

        public static List<ResourceItem> ToResourceItems(this IEnumerable<ResourceResponseDto>? dtos)
        {
            if (dtos == null)
            {
                return new List<ResourceItem>();
            }

            return dtos.Select(dto => dto.ToResourceItem()).ToList();
        }
    }
}