import { customerSchema } from '@/schema/customerSchema';
import { z } from 'zod';

export type Customer = {
  nombre: string;
  cedula: string;
  telefono: number;
  fecha: Date;
  ciudad: string;
  balance: number;
};

/*Agregar o Actualizar un  nuevo Customer*/

export type CustomerForm = z.infer<typeof customerSchema>

