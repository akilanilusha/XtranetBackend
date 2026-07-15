using IdentityService.Infrastructure.Repository;
using IdentityService.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Quickstart.Role
{
    [Authorize(Roles = "Admin")]
    public class RoleController : Controller
    {
        private readonly ApplicationDbContext _context;

        public RoleController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Role
        public async Task<IActionResult> Index()
        {
            var allRoles = _context.Roles.ToList();
            var allRoleModels = new List<ApplicationRole>();
            foreach (var role in allRoles)
            {
                var roleViewModal = new ApplicationRole();
                roleViewModal.Name = role.Name;
                roleViewModal.Id = role.Id;
                roleViewModal.ConcurrencyStamp = role.ConcurrencyStamp;
                roleViewModal.NormalizedName = role.NormalizedName;
                allRoleModels.Add(roleViewModal);
            }
            return View(allRoleModels);
        }

        // GET: Role/Details/5
        public async Task<IActionResult> Details(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var applicationRole = await _context.Roles
                .FirstOrDefaultAsync(m => m.Id == id);
            if (applicationRole == null)
            {
                return NotFound();
            }
            var roleViewModal = new ApplicationRole();
            roleViewModal.Name = applicationRole.Name;
            roleViewModal.Id = applicationRole.Id;
            roleViewModal.ConcurrencyStamp = applicationRole.ConcurrencyStamp;
            roleViewModal.NormalizedName = applicationRole.NormalizedName;

            return View(roleViewModal);
        }

        // GET: Role/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Role/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Id,Name,NormalizedName,ConcurrencyStamp")] ApplicationRole applicationRole)
        {
            if (ModelState.IsValid)
            {
                _context.Add(applicationRole);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(applicationRole);
        }

        // GET: Role/Edit/5
        public async Task<IActionResult> Edit(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var applicationRole = await _context.Roles.FindAsync(id);
            if (applicationRole == null)
            {
                return NotFound();
            }

            var roleViewModal = new ApplicationRole();
            roleViewModal.Name = applicationRole.Name;
            roleViewModal.Id = applicationRole.Id;
            roleViewModal.ConcurrencyStamp = applicationRole.ConcurrencyStamp;
            roleViewModal.NormalizedName = applicationRole.NormalizedName;

            return View(roleViewModal);
        }

        // POST: Role/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for 
        // more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("Id,Name,NormalizedName,ConcurrencyStamp")] ApplicationRole applicationRole)
        {
            if (id != applicationRole.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    var existingApplicationRole = await _context.Roles.FindAsync(id);
                    if (existingApplicationRole == null)
                    {
                        return NotFound();
                    }


                    existingApplicationRole.Name = applicationRole.Name;
                    existingApplicationRole.Id = applicationRole.Id;
                    existingApplicationRole.ConcurrencyStamp = applicationRole.ConcurrencyStamp;
                    existingApplicationRole.NormalizedName = applicationRole.NormalizedName;

                    _context.Update(existingApplicationRole);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ApplicationRoleExists(applicationRole.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            return View(applicationRole);
        }

        // GET: Role/Delete/5
        public async Task<IActionResult> Delete(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var applicationRole = await _context.Roles
                .FirstOrDefaultAsync(m => m.Id == id);
            if (applicationRole == null)
            {
                return NotFound();
            }

            return View(applicationRole);
        }

        // POST: Role/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var applicationRole = await _context.Roles.FindAsync(id);
            _context.Roles.Remove(applicationRole);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool ApplicationRoleExists(string id)
        {
            return _context.Roles.Any(e => e.Id == id);
        }
    }
}
