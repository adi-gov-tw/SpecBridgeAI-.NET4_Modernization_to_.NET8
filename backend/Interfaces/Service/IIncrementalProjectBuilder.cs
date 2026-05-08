/*
 * Interface overview: IIncrementalProjectBuilder applies functional modules to a baseline conversion
 * result, emitting progress as each module is integrated.
 * Methods:
 *   - BuildIncrementallyAsync(baseProject, modules, progressCallback): Sequentially applies modules and returns the updated project.
 */
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CodeUpdateAIBackEnd.Models;
using CodeUpdateAIBackEnd.Services;

namespace CodeUpdateAIBackEnd.Interfaces.Service
{
    /// <summary>
    /// Builds projects in incremental steps on top of a minimal viable baseline.
    /// </summary>
    public interface IIncrementalProjectBuilder
    {
        /// <summary>
        /// Applies a series of functional modules to the base project while reporting progress.
        /// </summary>
        /// <param name="baseProject">Baseline conversion result that already compiles.</param>
        /// <param name="modules">Functional modules to apply incrementally.</param>
        /// <param name="progressCallback">Progress callback invoked after each step.</param>
        Task<ConversionResult> BuildIncrementallyAsync(
            ConversionResult baseProject,
            List<FunctionalModule> modules,
            Func<IncrementalProgress, Task> progressCallback);
    }
}


