using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MedicalAppointment.API.DTOs.Department;
using MedicalAppointment.API.Services.Interface;

namespace MedicalAppointment.API.Controllers;

[ApiController]
[Route("api/departments")]
public class DepartmentController(IDepartmentService departmentService) : ControllerBase
{
    private readonly IDepartmentService _departmentService = departmentService;

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var departments = await _departmentService.GetAllAsync();
        return Ok(departments);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var department = await _departmentService.GetByIdAsync(id);
        return Ok(department);
    }

    [HttpGet("{id}/doctors")]
    public async Task<IActionResult> GetDoctors(int id, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        var result = await _departmentService.GetDoctorsAsync(id, page, pageSize);
        return Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Create(CreateDepartmentDto dto)
    {
        var department = await _departmentService.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = department.Id }, department);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Update(int id,UpdateDepartmentDto dto)
    {
        var department = await _departmentService.UpdateAsync(id, dto);
        return Ok(department);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Delete(int id)
    {
        await _departmentService.DeleteAsync(id);
        return NoContent();
    }

    [HttpPost("{id}/image")]
    [Authorize(Roles = "ADMIN")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> UploadImage(int id, [FromForm] IFormFile file)
    {
        var department = await _departmentService.UploadImageAsync(id, file);
        return Ok(department);
    }

    [HttpPost("{id}/image/url")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> SetImageUrl(int id, [FromBody] DepartmentImageUrlDto dto)
    {
        var department = await _departmentService.SetImageUrlAsync(id, dto.ImageUrl);
        return Ok(department);
    }

    [HttpDelete("{id}/image")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> DeleteImage(int id)
    {
        var department = await _departmentService.DeleteImageAsync(id);
        return Ok(department);
    }
}
